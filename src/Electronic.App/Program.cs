using System.Text;

namespace Electronic.App;

internal static class Program
{
    private static int Main(string[] args)
    {
        var data = args switch
        {
            [] => AppFolders.DefaultData,
            ["--data", var folder] => folder,
            _ => null,
        };
        if (data is null)
        {
            Console.Error.WriteLine("Usage: Electronic.App [--data <folder>]");
            return 2;
        }

        // A redirected output would otherwise take the code page of Windows, which lacks some characters.
        Console.OutputEncoding = Encoding.UTF8;
        Startup.Run(new AppFolders(AppContext.BaseDirectory, data), Console.Out);
        return 0;
    }
}
