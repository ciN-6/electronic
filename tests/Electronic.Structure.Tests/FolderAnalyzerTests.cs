using Microsoft.CodeAnalysis;

namespace Electronic.Structure.Tests;

public sealed class FolderAnalyzerTests
{
    private const string Panels = "Core.Rules names Core.Panels: a folder sees no other; "
        + "go through the host, Core.Contract or an id";

    private const string Root = "Core.Rules names CoreMod at the root of Core, which no folder sees; "
        + "go through the host, Core.Contract or an id";

    /// <summary>One mention of each kind, each on line 3 of a type of Rules.</summary>
    [Theory]
    [InlineData("class A : Core.Panels.Shop;")]
    [InlineData("class A : Core.Panels.IShown;")]
    [InlineData("[Core.Panels.Shop] class A;")]
    [InlineData("class A { System.Collections.Generic.List<Core.Panels.Shop>? F; }")]
    [InlineData("class A { Core.Panels.Box<int>? F; }")]
    [InlineData("class A { Core.Panels.Shop[]? F; }")]
    [InlineData("class A { (int, Core.Panels.Shop) F; }")]
    [InlineData("class A { string F = nameof(Core.Panels.Shop); }")]
    [InlineData("class A { string F = nameof(Core.Panels.Shop.Open); }")]
    [InlineData("class A { const int F = Core.Panels.Shop.Max; }")]
    [InlineData("class A { object F = typeof(Core.Panels.Shop); }")]
    [InlineData("class A { object F = Core.Panels.Shop.Instance; }")]
    [InlineData("class A { object F = Core.Panels.Shop.Open(); }")]
    [InlineData("class A { object F = new Core.Panels.Shop.Shelf(); }")]
    [InlineData("class A<T> where T : Core.Panels.Shop;")]
    [InlineData("delegate Core.Panels.Shop A();")]
    public async Task A_mention_of_another_folder_is_a_fault_on_its_line(string mention)
    {
        var faults = await Sources.Faults(("A.cs", $"namespace Core.Rules;\n\n{mention}"));

        Assert.Equal([$"3: {Panels}"], faults);
    }

    [Theory]
    [InlineData("Panels")]
    [InlineData("Parts")]
    [InlineData("Rules")]
    [InlineData("Techs")]
    [InlineData("Validations")]
    public async Task Each_of_the_five_folders_is_closed_to_the_others(string folder)
    {
        var other = folder == "Panels" ? "Rules" : "Panels";

        var faults = await Sources.Faults(("A.cs", $$"""
            namespace Core.{{folder}} { public class Seen; }
            namespace Core.{{other}} { class A : Core.{{folder}}.Seen; }
            """));

        Assert.Equal(
            [$"2: Core.{other} names Core.{folder}: a folder sees no other; go through the host, Core.Contract or an id"],
            faults);
    }

    /// <summary>Mentions that name no type: what is inferred, reached through a value or written with an alias.</summary>
    [Theory]
    [InlineData("var shop = Make();", 1)]
    [InlineData("var shops = new[] { Make() };", 1)]
    [InlineData("foreach (var shop in new[] { Make() }) { }", 1)]
    [InlineData("if (Make() is var shop) { }", 1)]
    [InlineData("var (shop, n) = Pair();", 1)]
    [InlineData("Take(new());", 1)]
    [InlineData("int price = Make().Price;", 1)]
    [InlineData("int first = Make()[0];", 1)]
    public async Task An_unnamed_type_or_member_of_another_folder_is_a_fault(string statement, int expected)
    {
        // Hidden.cs hands Rules what comes from Panels: its own faults are left out, and only the statement counts.
        var faults = await Sources.FaultsIn("A.cs", ("A.cs", $$"""
            using static Core.Rules.Hidden;
            namespace Core.Rules
            {
                class A
                {
                    void M()
                    {
                        {{statement}}
                    }
                }
            }
            """), ("Hidden.cs", """
            namespace Core.Rules;
            static class Hidden
            {
                public static Core.Panels.Shop Make() => new();
                public static (Core.Panels.Shop, int) Pair() => (new(), 0);
                public static void Take(Core.Panels.Shop shop) { }
            }
            """));

        Assert.Equal(Enumerable.Repeat($"8: {Panels}", expected), faults);
    }

    [Fact]
    public async Task A_call_of_an_extension_method_of_another_folder_is_a_fault()
    {
        var faults = await Sources.Faults(("A.cs", """
            using Core.Panels;
            namespace Core.Rules;
            class A { int F =
                3.Twice(); }
            """));

        Assert.Equal([$"1: {Panels}", $"4: {Panels}"], faults);
    }

    [Theory]
    [InlineData("using Core.Panels;")]
    [InlineData("using P = Core.Panels;")]
    [InlineData("using static Core.Panels.Shop;")]
    [InlineData("using S = Core.Panels.Shop;")]
    public async Task A_using_of_another_folder_is_a_fault(string directive)
    {
        Assert.Equal([$"1: {Panels}"], await Sources.Faults(("A.cs", $"{directive}\nnamespace Core.Rules;\nclass A;")));
        Assert.Equal(
            [$"2: {Panels}"],
            await Sources.Faults(("B.cs", $"namespace Core.Rules {{\n{directive}\nclass B; }}")));
    }

    [Theory]
    [InlineData("using P = Core.Panels;", "P.Shop")]
    [InlineData("using S = Core.Panels.Shop;", "S")]
    [InlineData("using S = System.Collections.Generic.List<Core.Panels.Shop>;", "S")]
    public async Task A_use_of_an_alias_is_a_fault_too(string directive, string type)
    {
        var faults = await Sources.Faults(("A.cs", $"{directive}\nnamespace Core.Rules;\nclass A {{\n{type}? F; }}"));

        Assert.Equal([$"1: {Panels}", $"4: {Panels}"], faults);
    }

    [Theory]
    [InlineData("global using Core.Panels;")]
    [InlineData("global using P = Core.Panels;")]
    public async Task A_global_using_of_a_folder_is_a_fault(string directive)
    {
        var faults = await Sources.Faults(("Usings.cs", directive));

        Assert.Equal(
            ["1: A global using opens Core.Panels to every folder, and a folder sees no other; "
                + "go through the host, Core.Contract or an id"],
            faults);
    }

    [Fact]
    public async Task A_global_using_of_a_type_is_a_fault()
    {
        var faults = await Sources.Faults(("Usings.cs", "global using static Core.Panels.Shop;\nnamespace Core.Rules;"));

        Assert.Equal([$"1: {Panels}"], faults);
    }

    [Theory]
    [InlineData("object F = typeof(Core.CoreMod);")]
    [InlineData("int F = Core.CoreMod.Count;")]
    [InlineData("Core.CoreMod.Nested? F;")]
    [InlineData("CoreMod? F;")]
    public async Task No_folder_sees_the_root(string member)
    {
        var faults = await Sources.Faults(("A.cs", $"namespace Core.Rules;\nclass A {{\n{member} }}"));

        Assert.Equal([$"3: {Root}"], faults);
    }

    [Fact]
    public async Task A_sub_namespace_belongs_to_its_folder()
    {
        var faults = await Sources.Faults(("A.cs", """
            namespace Core.Rules.Orders { class Order : Core.Panels.IShown; }
            namespace Core { namespace Rules { class Money : Core.Panels.IShown; } }
            """));

        Assert.Equal([$"1: {Panels}", $"2: {Panels}"], faults);
    }

    [Fact]
    public async Task Its_folder_and_the_contracts_are_allowed()
    {
        Assert.Empty(await Sources.Faults(("A.cs", """
            using Core.Contract;
            using Core.Rules.Orders;
            using Electronic.Contract;
            namespace Core.Rules
            {
                /// <summary>Unlike <see cref="Core.Panels.Shop"/> and <see cref="Core.CoreMod"/>.</summary>
                // Core.Panels.Shop
                class Money : IPart
                {
                    Order? order;
                    Command? command;
                    object F() { var copy = order; return copy!; }
                }
            }
            namespace Core.Rules.Orders { class Order { Money? money; } }
            """)));
    }

    [Fact]
    public async Task The_mod_class_sees_every_folder()
    {
        Assert.Empty(await Sources.Faults(("Mod.cs", """
            using Core.Panels;
            namespace Core;
            public sealed partial class Registration
            {
                void M() { var shop = Shop.Open(); var max = Shop.Max; Core.Panels.Box<Shop>? box = null; }
            }
            """)));
    }

    [Theory]
    [InlineData("View.g.cs", "")]
    [InlineData("View.cs", "// <auto-generated/>\n")]
    public async Task Generated_code_is_not_analyzed(string path, string header)
    {
        Assert.Empty(await Sources.Faults(
            (path, header + "using Core.Panels;\nnamespace Core.Rules;\nclass A { Shop? F; }")));
    }

    [Fact]
    public async Task A_place_is_reported_once_as_an_error()
    {
        var diagnostic = Assert.Single(await Sources.Analyze(
            ("A.cs", "namespace Core.Rules;\nclass A { int F = Core.Panels.Shop.Instance.Price; }")));

        Assert.Equal("ELS0001", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
    }

    [Theory]
    [InlineData("#pragma warning disable ELS0001", false)]
    [InlineData("#pragma warning disable", false)]
    [InlineData("", true)]
    public async Task The_rule_cannot_be_silenced(string line, bool noWarn)
    {
        var source = $"namespace Core.Rules;\n{line}\nclass A : Core.Panels.Shop;";

        var diagnostic = Assert.Single(await Sources.Analyze(noWarn, ("A.cs", source)));

        Assert.Equal(("ELS0001", false), (diagnostic.Id, diagnostic.IsSuppressed));
    }
}
