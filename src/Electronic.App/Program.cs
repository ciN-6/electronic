using System.Diagnostics;
using System.Text;
using Avalonia;
using Electronic.Host.Logic;

namespace Electronic.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (Launch.Parse(args) is not { } launch)
        {
            Console.Error.WriteLine(Launch.Usage);
            return 2;
        }

        // A redirected output would otherwise take the code page of Windows, which lacks some characters.
        Console.OutputEncoding = Encoding.UTF8;
        var data = Path.GetFullPath(launch.Data ?? AppFolders.DefaultData);
        var folders = new AppFolders(AppContext.BaseDirectory, data);
        if (launch.ReportOnly)
        {
            Startup.Run(folders, Console.Out);
            return 0;
        }

        var start = Startup.Begin(folders, Console.Out);
        Navigator? navigator = null;
        Restart? restart = null;
        int exit;
        try
        {
            exit = AppBuilder
                .Configure(() => new App(Window))
                .UsePlatformDetect()
                .WithInterFont()
                .StartWithClassicDesktopLifetime([]);
        }
        finally
        {
            navigator?.Dispose();
        }

        // Only now: the playthrough it opens is free.
        if (restart is not null)
        {
            var (file, arguments) = Launch.Again(Environment.ProcessPath!, Environment.GetCommandLineArgs()[0], data, restart);
            Process.Start(new ProcessStartInfo(file, arguments))?.Dispose();
        }

        return exit;

        MainWindow Window()
        {
            var window = new MainWindow(new(start.Texts));
            navigator = new(
                window, folders, start, TimeProvider.System, (playthrough, save) => new LogicThread(playthrough, save),
                asked => restart = asked, Console.Error);
            // Once shown, so that a restart asked at once still has a window to close.
            var opened = false;
            window.Opened += (_, _) =>
            {
                if (!opened)
                    navigator.Start(launch.Open, launch.Accepted);
                opened = true;
            };
            return window;
        }
    }
}
