using System.Globalization;
using Avalonia.Controls;
using Avalonia.Threading;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Logic;
using Electronic.Host.Mods;
using Electronic.Host.Saves;

namespace Electronic.App;

/// <summary>
/// Takes the window from the main menu to a playthrough and back: it opens what the player chooses, says what there is to
/// say or ask about it, and closes it, saved or not.
/// </summary>
internal sealed class Navigator : IDisposable
{
    private readonly MainWindow _window;
    private readonly AppFolders _folders;
    private readonly Prepared _start;
    private readonly TimeProvider _time;
    private readonly Func<Playthrough, Func<PlaythroughSave, Message?>, ILogicChannels> _logic;
    private readonly Action<Restart> _restart;
    private readonly TextWriter _output;
    private readonly ModLoaderOptions _options;
    private readonly SaveFolder _saves;
    private readonly PlaythroughOpener _opener;

    // The program's texts, for the menu and what is said over it.
    private readonly MessageFormatter _program;

    // With the texts of the mods over them; null until mods are loaded.
    private MessageFormatter? _mods;

    // The playthrough open, if one is.
    private Playing? _playing;
    private long _leaves;

    /// <param name="logic">Makes the logic of a playthrough, which writes it with the second argument.</param>
    /// <param name="restart">Told before the window closes, for the program to start again once it has.</param>
    public Navigator(
        MainWindow window, AppFolders folders, Prepared start, TimeProvider time,
        Func<Playthrough, Func<PlaythroughSave, Message?>, ILogicChannels> logic, Action<Restart> restart, TextWriter output)
    {
        _window = window;
        _folders = folders;
        _start = start;
        _time = time;
        _logic = logic;
        _restart = restart;
        _output = output;
        _options = Startup.Options(folders);
        _saves = new(folders.Saves, time);
        _opener = new(_options, _saves);
        _program = new(start.Texts);
        window.Closing += OnClosing;
        Dispatcher.UIThread.UnhandledException += OnFault;
    }

    /// <summary>Shows the main menu, then opens <paramref name="open"/> if given.</summary>
    /// <param name="accepted">The mods the player already said to open without.</param>
    public void Start(string? open = null, IReadOnlySet<string>? accepted = null)
    {
        ShowMenu();
        if (open is not null)
            Open(open, accepted);
    }

    /// <summary>Closes the playthrough still open, without saving it.</summary>
    public void Dispose()
    {
        _window.Closing -= OnClosing;
        Dispatcher.UIThread.UnhandledException -= OnFault;
        ClosePlaythrough();
    }

    public void Log(string line)
    {
        _output.WriteLine(line);
        try
        {
            File.AppendAllLines(_folders.LogFile, [line]);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _output.WriteLine(error.Message);
        }
    }

    private void ShowMenu() => _window.ShowScreen(new MainMenuView(
        ModCatalog.Read(_options), _saves, _program, id => Open(id), NewPlaythrough, _window.Close));

    private void NewPlaythrough(string name, IReadOnlySet<string> mods, string? mode)
    {
        if (_opener.Create(name, mods, mode, out var id) is { } refusal)
        {
            Say(_program.Format(refusal));
            return;
        }

        // Made, it is one of the saved playthroughs whatever opening it comes to: the page that made it is out of date.
        ShowMenu();
        Open(id!);
    }

    private void Open(string id, IReadOnlySet<string>? accepted = null)
    {
        var loaded = _opener.Loaded;
        var result = _opener.Open(id, accepted);
        if (_opener.Loaded is { } mods && mods != loaded)
            _mods = Startup.Report(_folders, mods, _start, _output).Formatter;

        switch (result)
        {
            case PlaythroughRefused refused:
                Say(_program.Format(refused.Reason));
                break;
            case PlaythroughAsks asks:
                var list = string.Join('\n', asks.Mods.Select(mod => _program.Format(new(
                    "app.mod-out", MessageArgument.Raw("mod", mod.Name), MessageArgument.Nested("reason", mod.Reason)))));
                _window.Ask(
                    _program.Format(new("app.mods-out", MessageArgument.Raw("mods", list))),
                    new(Text("app.cancel")),
                    new(Text("app.open-anyway"), () => Open(id, asks.Accepting)));
                break;
            case PlaythroughRestarts restarts:
                _restart(new(restarts.Id, restarts.Accepted));
                _window.Close();
                break;
            case PlaythroughOpened opened:
                Play(opened);
                break;
        }
    }

    private void Play(PlaythroughOpened opened)
    {
        var formatter = _mods!;
        var logic = _logic(opened.Playthrough, opened.File.Write);
        // Before the view: should it fail, the playthrough is closed with the rest.
        var playing = _playing = new(logic, opened.File, formatter);
        var view = new PlaythroughView(logic, opened.Playthrough, formatter, _time, Log, () => Leave(quit: false), Hear, _opener.Loaded);
        playing.View = view;
        _window.ShowScreen(view);

        var build = opened.Playthrough.Build;
        if (build.HasGhosts)
            view.NotifyGhosts(new("app.ghosts", MessageArgument.List("mods", [.. opened.GhostMods.Select(mod => mod.Name)])));

        if (opened.File.FromBackup)
        {
            var date = opened.File.Save.SavedAt.ToLocalTime().ToString(MainMenuView.DateFormat, CultureInfo.InvariantCulture);
            Say(formatter.Format(new("app.opened-backup", MessageArgument.Raw("date", date))));
        }
    }

    private void Leave(bool quit, bool save = true)
    {
        var playing = _playing!;
        // Already leaving: a request to close the window then closes it once left.
        if (playing.Leaving is { } under)
        {
            playing.Leaving = under with { Quit = under.Quit || quit };
            return;
        }

        playing.Leaving = new(++_leaves, quit);
        playing.Logic.Send(new Leave(_leaves, save));
    }

    private void Hear(LogicEvent logicEvent)
    {
        if (_playing is not { } playing)
            return;

        switch (logicEvent)
        {
            case PlaythroughLeft when playing.Leaving is { } leaving:
                ClosePlaythrough();
                if (leaving.Quit)
                    _window.Close();
                else
                    ShowMenu();
                break;
            case SaveRefused refused when playing.Leaving is { } leaving && refused.Number == leaving.Number:
                playing.Leaving = null;
                Log(playing.Formatter.Format(refused.Reason));
                _window.Ask(
                    playing.Formatter.Format(refused.Reason),
                    new(Text("app.stay")),
                    new(Text("app.leave-without-saving"), () => Leave(leaving.Quit, save: false)));
                break;
            case SaveRefused refused:
                Log(playing.Formatter.Format(refused.Reason));
                playing.View!.Notify(refused.Reason);
                break;
            case LogicFailed failed:
                var reason = playing.Formatter.Format(failed.Reason);
                Log(reason);
                ClosePlaythrough();
                ShowMenu();
                Say(reason);
                break;
        }
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_playing is null)
            return;

        e.Cancel = true;
        // Minimised, it would show neither the frames that hear the logic nor a question.
        if (_window.WindowState == WindowState.Minimized)
            _window.WindowState = WindowState.Normal;
        Leave(quit: true);
    }

    private void OnFault(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        Log(e.Exception.ToString());
        // Thrown during a layout pass, it leaves the window never to lay out again on its own (Avalonia 12.2): one more
        // pass, once this is dealt with, sets it going.
        Dispatcher.UIThread.Post(_window.UpdateLayout);
        // A panel that threw shows it in its tab, and the rest goes on.
        if (_playing?.View?.Blame(e.Exception) == true)
            return;

        var wasPlaying = _playing is not null;
        ClosePlaythrough();
        ShowMenu();
        Say(_program.Format(new(
            wasPlaying ? "app.game-failed" : "app.failed", MessageArgument.Raw("file", _folders.LogFile))));
    }

    /// <summary>The logic stops before the file it writes is let go.</summary>
    private void ClosePlaythrough()
    {
        if (_playing is not { } playing)
            return;

        _playing = null;
        try
        {
            (playing.Logic as IDisposable)?.Dispose();
        }
        finally
        {
            playing.File.Dispose();
        }
    }

    private void Say(string text) => _window.Ask(text, new(Text("app.ok")));

    private string Text(string key) => _program.Format(new(key));

    private sealed class Playing(ILogicChannels logic, OpenPlaythrough file, MessageFormatter formatter)
    {
        public ILogicChannels Logic { get; } = logic;

        public OpenPlaythrough File { get; } = file;

        public MessageFormatter Formatter { get; } = formatter;

        public PlaythroughView? View { get; set; }

        /// <summary>The command under way, and whether the window closes once it is done.</summary>
        public (long Number, bool Quit)? Leaving { get; set; }
    }
}
