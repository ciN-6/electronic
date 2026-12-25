using System.Reflection;

namespace Electronic.Host.Mods;

/// <summary>Runs the code of a mod: whatever it throws refuses it. What the program's own code throws goes through.</summary>
internal static class ModCode
{
    public static T Run<T>(string? mod, string? file, Func<T> code)
    {
        try
        {
            return code();
        }
        catch (Exception thrown) when (mod is not null && thrown is not ModFault and not ItemRefusal)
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
