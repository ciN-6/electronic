using System.Text;
using Avalonia;
using Electronic.Host;
using Electronic.Host.Logic;

namespace Electronic.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var rest = args.Where(arg => arg != "--report-only").ToArray();
        var data = rest switch
        {
            [] => AppFolders.DefaultData,
            ["--data", var folder] => folder,
            _ => null,
        };
        if (data is null)
        {
            Console.Error.WriteLine("Usage: Electronic.App [--data <folder>] [--report-only]");
            return 2;
        }

        // A redirected output would otherwise take the code page of Windows, which lacks some characters.
        Console.OutputEncoding = Encoding.UTF8;
        var folders = new AppFolders(AppContext.BaseDirectory, data);
        var loaded = Startup.Run(folders, Console.Out);
        if (rest.Length < args.Length)
            return 0;

        var playthrough = Playthrough.From(loaded.Mods);
        using var logic = new LogicThread(playthrough);
        return AppBuilder
            .Configure(() => new App(Window))
            .UsePlatformDetect()
            .WithInterFont()
            .StartWithClassicDesktopLifetime([]);

        MainWindow Window()
        {
            var window = new MainWindow(loaded.Formatter);
            // The main menu is not wired yet (#69).
            window.ShowScreen(new PlaythroughView(logic, playthrough, loaded.Formatter, TimeProvider.System, Log, () => { }));
            return window;
        }

        void Log(string line)
        {
            Console.Error.WriteLine(line);
            try
            {
                File.AppendAllLines(folders.LogFile, [line]);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine(error.Message);
            }
        }
    }
}
