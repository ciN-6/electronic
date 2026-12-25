using System.Reflection;

namespace Electronic.Host.Mods;

/// <summary>Runs the code of a mod: whatever it throws refuses it. What the program's own code throws goes through.</summary>
internal static class ModCode
{
    /// <param name="reading">The reader being run, whose refusals are the only ones that are not an exception.</param>
    public static T Run<T>(string? mod, string? file, Func<T> code, ItemRead? reading = null)
    {
        try
        {
            return code();
        }
        // A refusal or a fault kept from earlier and thrown again is an exception like any other.
        catch (Exception thrown) when (mod is not null && thrown is not ModFault { Spent: false }
            && !(thrown is ItemRefusal refusal && refusal.Read == reading))
        {
            var cause = thrown;
            while (cause is TargetInvocationException or TypeInitializationException && cause.InnerException is { } inner)
                cause = inner;

            throw new ModFault(mod, ModMessages.Exception(cause.GetType().Name, Text(cause)), file);
        }
    }

    // The message is the mod's code too.
    private static string Text(Exception exception)
    {
        try
        {
            return exception.Message ?? "";
        }
        catch (Exception)
        {
            return "";
        }
    }
}
