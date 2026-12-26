using System.Text.Json;
using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>
/// Puts the layers of each item together: the files merged and read, those after code starting from nothing, and the
/// faults laid on the mod that made them.
/// </summary>
internal sealed class ItemResolver(PointTable point, ItemEntry item, ItemClasses classes, List<Message> log)
{
    private readonly List<DataFile> _files = [];

    public static void Resolve(ItemStore store, ItemClasses classes, List<Message> log)
    {
        foreach (var point in store.Points)
        {
            foreach (var item in point.Entries)
                new ItemResolver(point, item, classes, log).Resolve();
        }
    }

    private void Resolve()
    {
        foreach (var layer in item.Layers)
        {
            if (layer.File is null)
                Replace(layer);
            else if (layer.File.Json.ValueKind == JsonValueKind.Null)
                Remove(layer.File.Mod);
            else
                _files.Add(layer.File);
        }

        Settle();
    }

    private void Replace(Layer layer)
    {
        Settle();
        LogReplaced(layer.Mod);
        item.Result = new(layer.Code, layer.Mod, null, layer.Mod is { } mod ? [mod] : []);
        item.RemovedBy = null;
    }

    private void Remove(string mod)
    {
        Settle();
        if (item.Result is null)
            log.Add(ModMessages.NothingToRemove(point.Id, item.Id, mod));
        else if (item.Result.Data is not { } data)
            log.Add(ModMessages.CodeItemKept(point.Id, item.Id, mod));
        else
        {
            log.Add(ModMessages.Removed(point.Id, item.Id, mod, [data.Mod]));
            item.Result = null;
            item.RemovedBy = mod;
        }
    }

    /// <summary>Reads the files gathered so far; when they make an item, it takes the place of what was there.</summary>
    private void Settle()
    {
        if (_files.Count == 0)
            return;

        var files = _files.ToList();
        _files.Clear();
        var (data, changes) = Merger.Merge(files);
        var read = new ItemRead(point.Id, item.Id, classes);
        object? value;
        try
        {
            value = Read(read, data);
        }
        catch (ItemRefusal refusal) when (refusal.Read == read && refusal.Kind == RefusalKind.Missing)
        {
            GivenOrBroken(files, refusal.Path);
            return;
        }
        catch (ItemRefusal refusal) when (refusal.Read == read)
        {
            var (mod, file) = (refusal.Node.Mod, refusal.Node.File);
            throw new ModFault(mod, refusal.Kind == RefusalKind.WrongValue
                ? ModMessages.WrongValue(point.Id, item.Id, refusal.Path)
                : ModMessages.RefusedValue(point.Id, item.Id, refusal.Path, refusal.Reason!), file);
        }

        if (read.Unknown(data) is { } unknown)
        {
            throw new ModFault(
                unknown.Node.Mod, ModMessages.UnknownDataField(point.Id, item.Id, unknown.Path), unknown.Node.File);
        }

        Report(files, changes);
        item.Result = new(value, null, data, [.. files.Select(file => file.Mod)]);
        item.RemovedBy = null;
    }

    private object? Read(ItemRead read, MergedObject data)
    {
        try
        {
            return ModCode.Run(point.Owner, data.File, () => point.Read(new FieldsView(read, data, "")), read);
        }
        finally
        {
            read.End();
        }
    }

    /// <summary>
    /// A field is missing: if fewer files made a whole item, the mod of the next one broke it; else nobody gave the item,
    /// and these files only change it.
    /// </summary>
    private void GivenOrBroken(List<DataFile> files, string field)
    {
        for (var count = files.Count - 1; count > 0; count--)
        {
            if (!ReadsWhole(files.GetRange(0, count), field))
                continue;

            var broke = files[count];
            throw new ModFault(broke.Mod, ModMessages.MissingFieldBroken(point.Id, item.Id, field), broke.Path);
        }

        log.Add(ModMessages.IgnoredItem(point.Id, item.Id, files.Select(f => f.Mod), field));
    }

    /// <summary>
    /// Whether these files alone made an item that had <paramref name="field"/>. Only the final merge refuses anyone.
    /// </summary>
    private bool ReadsWhole(List<DataFile> files, string field)
    {
        var data = Merger.Merge(files).Item;
        try
        {
            Read(new(point.Id, item.Id, classes), data);
            return true;
        }
        catch (ItemRefusal refusal) when (refusal.Kind != RefusalKind.Missing)
        {
            // The reader stopped at a value: it says nothing of the fields it had not reached.
            return data.Holds(field);
        }
        catch (Exception)
        {
            return false;
        }
    }

    // An item replaced whole, by code or by the files that follow code.
    private void LogReplaced(string? by)
    {
        if (item.Result is { } old)
            log.Add(ModMessages.Override(point.Id, item.Id, [], Name(by), [Name(old.Mod)]));
    }

    private void Report(List<DataFile> files, List<Changes> changes)
    {
        LogReplaced(files[0].Mod);
        var givers = new List<string> { files[0].Mod };
        foreach (var change in changes)
        {
            foreach (var field in change.NothingAt)
                log.Add(ModMessages.NothingToRemoveField(point.Id, item.Id, change.Mod, field));

            if (change.Fields.Count > 0)
            {
                // A change that only adds overrides those who gave the item.
                var overridden = change.Overridden.Count > 0 ? change.Overridden : [.. givers];
                log.Add(ModMessages.Override(point.Id, item.Id, change.Fields, change.Mod, overridden));
            }

            givers.Add(change.Mod);
        }
    }

    private static string Name(string? mod) => mod ?? ModRegistry.ProgramName;
}
