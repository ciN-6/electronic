using System.Reflection;
using System.Runtime.Loader;
using Avalonia.Controls;
using Electronic.App.Panels;
using Electronic.Contract.Panels;
using Electronic.Host.Mods;
using Electronic.Host.Tests;

namespace Electronic.App.Tests;

/// <summary>
/// Which panel is blamed for what reached the dispatcher, over two mods loaded by the real loader: <c>shared</c>, with a
/// contract assembly and two panels, and <c>owner</c>, which depends on it and has one.
/// </summary>
public sealed class PanelBlameTests : IDisposable
{
    private readonly TestMods _mods = new();
    private readonly LoadedMods _loaded;
    private readonly List<PanelHost> _hosts;

    public PanelBlameTests()
    {
        string[] avalonia =
        [
            typeof(IPanel).Assembly.Location, typeof(Control).Assembly.Location, typeof(Avalonia.Visual).Assembly.Location,
        ];
        _mods.Manifest("shared", "1.0.0", "0.2.0",
            "\"panels\": \"0.2.0\"", TestMods.Contract("Shared.Contract"), TestMods.Code("shared"));
        var contract = _mods.Compile("shared", "Shared.Contract", """
            namespace Shared.Contract
            {
                public static class Bridge
                {
                    // What shared does in its own assembly, which no other mod may reference.
                    public static Action IntoShared;
                    public static Action<Action> ThroughHelper;
                    public static Action<Action> ThroughFirst;
                    public static void Fail() => throw new InvalidOperationException("thrown in the contract");
                }
            }
            """);
        _mods.Compile("shared", "shared", Panels("""
            public static class Helper
            {
                public static void Run(Action run) => run();
                public static void Throw() => throw new InvalidOperationException("thrown in shared");
            }
            public sealed class First : Panel
            {
                public static void Run(Action run) => run();
            }
            public sealed class Second : Panel { }
            """, """
            Shared.Contract.Bridge.IntoShared = Shared.Helper.Throw;
            Shared.Contract.Bridge.ThroughHelper = Shared.Helper.Run;
            Shared.Contract.Bridge.ThroughFirst = Shared.First.Run;
            """, ("first", "First"), ("second", "Second")), [.. avalonia, contract]);
        _mods.Manifest("owner", "1.0.0", "0.2.0", "\"panels\": \"0.2.0\"", TestMods.Code("owner"), TestMods.Deps("shared"));
        _mods.Compile("owner", "owner", Panels("""
            public sealed class Third : Panel
            {
                public static void IntoShared() => Shared.Contract.Bridge.IntoShared();
                public static void UnderHelper() => Shared.Contract.Bridge.ThroughHelper(Throw);
                public static void UnderFirst() => Shared.Contract.Bridge.ThroughFirst(Throw);
                public static void IntoContract() => Shared.Contract.Bridge.Fail();
                private static void Throw() => throw new InvalidOperationException("thrown in owner");
            }
            """, "", ("third", "Third")), [.. avalonia, contract]);

        _loaded = _mods.Load(new AppRegistration(), panels: true);
        Assert.Empty(_loaded.Refused);
        _hosts = [.. _loaded.Items(PanelPoints.Panels).Select(item => new PanelHost(null!, item.Id, item.Item))];
    }

    public void Dispose() => _mods.Dispose();

    [Fact]
    public void The_panel_under_the_input_is_blamed_when_its_mod_is_in_the_trace() =>
        Assert.Equal("third", Blamed("IntoShared", under: "third"));

    [Fact]
    public void Without_input_the_mods_are_tried_from_the_outermost_of_the_trace()
    {
        Assert.Equal("third", Blamed("IntoShared", under: null));
        // Here shared calls owner, so it is the outer of the two.
        Assert.Equal("first", Blamed("UnderFirst", under: null, fromOutside: true));
    }

    [Fact]
    public void A_mod_whose_panels_do_not_match_leaves_its_turn_to_the_next() =>
        Assert.Equal("third", Blamed("UnderHelper", under: null, fromOutside: true));

    [Fact]
    public void A_mod_seen_only_in_its_contract_is_not_blamed_while_another_is_there() =>
        Assert.Equal("third", Blamed("IntoContract", under: "first"));

    /// <param name="method">What <c>owner</c> does that ends in a throw.</param>
    /// <param name="fromOutside">The test calls shared itself, so that no frame of owner is outside shared's.</param>
    private string? Blamed(string method, string? under, bool fromOutside = false)
    {
        var owner = _hosts.Single(host => host.Id == "third").Panel.GetType();
        var run = owner.GetMethod(method)!.CreateDelegate<Action>();
        if (fromOutside)
        {
            var bridge = AssemblyLoadContext.GetLoadContext(owner.Assembly)!
                .LoadFromAssemblyName(new("Shared.Contract")).GetType("Shared.Contract.Bridge")!;
            var through = (Action<Action>)bridge.GetField(method.Replace("Under", "Through", StringComparison.Ordinal))!.GetValue(null)!;
            var thrower = owner.GetMethod("Throw", BindingFlags.NonPublic | BindingFlags.Static)!.CreateDelegate<Action>();
            run = () => through(thrower);
        }

        var thrown = Assert.ThrowsAny<Exception>(run);
        return PanelBlame.Find(thrown, _hosts, _hosts.SingleOrDefault(host => host.Id == under), _loaded.Mods)?.Id;
    }

    // A mod's class, its panels and the classes of one test.
    private static string Panels(string classes, string register, params (string Id, string Class)[] panels)
    {
        var space = classes.Contains("Third", StringComparison.Ordinal) ? "Owner" : "Shared";
        var adds = string.Concat(panels.Select(panel =>
            $"registry.Add(Electronic.Contract.Panels.PanelPoints.Panels, \"{panel.Id}\", new {space}.{panel.Class}());"));
        var code = $$"""
            namespace {{space}}
            {
                public abstract class Panel : Electronic.Contract.Panels.IPanel
                {
                    public string TitleKey => "title";
                    public Electronic.Contract.DrawerSide DefaultDrawer => Electronic.Contract.DrawerSide.Left;
                    public bool IsAvailable(Electronic.Contract.IPlaythroughState state) => true;
                    public Avalonia.Controls.Control CreateView(Electronic.Contract.Panels.IPanelContext context) => null;
                }
                {{classes}}
            }
            namespace Test
            {
                public sealed class Mod : Electronic.Contract.IModClass
                {
                    public void Register(Electronic.Contract.IModRegistry registry)
                    {
                        {{register}}
                        {{adds}}
                    }
                }
            }
            """;
        return code;
    }
}
