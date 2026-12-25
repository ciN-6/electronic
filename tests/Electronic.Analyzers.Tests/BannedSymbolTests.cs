namespace Electronic.Analyzers.Tests;

/// <summary>
/// The ban rule looks at the same uses as BannedApiAnalyzers: calls, <c>new</c>, member
/// references, operators, conversions, <c>typeof</c>, attributes, base types and type arguments.
/// </summary>
public sealed class BannedSymbolTests
{
    [Fact]
    public void Creating_a_Random_is_an_error_on_its_line()
    {
        var reported = Analysis.Run(Analysis.InMethod("_ = new System.Random();"));

        var diagnostic = Assert.Single(reported);
        Assert.Equal(DeterminismAnalyzer.BannedSymbolId, diagnostic.Id);
        Assert.Equal(5, diagnostic.Line);
        Assert.Equal("T:System.Random", diagnostic.Entry);
    }

    [Fact]
    public void Declaring_a_parameter_of_a_banned_type_is_not_a_use()
    {
        Assert.Empty(Analysis.Run(InMethodTaking("System.Random random", "_ = random;")));
    }

    [Fact]
    public void Calling_a_method_of_a_banned_type_is_reported()
    {
        AssertBannedOnLine5("T:System.Random", InMethodTaking("System.Random random", "_ = random.Next();"));
    }

    [Fact]
    public void Calling_an_extension_method_of_a_banned_namespace_is_reported()
    {
        var reported = Analysis.Run(
            """
            using System.Threading.Tasks;

            internal sealed class Snippet
            {
                internal void Run(System.IAsyncDisposable disposable) => disposable.ConfigureAwait(false);
            }
            """);

        var diagnostic = Assert.Single(reported);
        Assert.Equal(5, diagnostic.Line);
        Assert.Equal("N:System.Threading", diagnostic.Entry);
    }

    [Fact]
    public void Referencing_a_method_of_a_banned_type_is_reported()
    {
        AssertBannedOnLine5("T:System.Random", InMethodTaking("System.Random random", "System.Func<int> next = random.Next;"));
    }

    [Fact]
    public void Reading_a_field_of_a_banned_namespace_is_reported()
    {
        AssertBannedOnLine5("N:System.Threading", Analysis.InMethod("_ = System.Threading.Timeout.Infinite;"));
    }

    [Fact]
    public void Reading_a_property_of_a_banned_type_is_reported()
    {
        AssertBannedOnLine5("T:System.Random", Analysis.InMethod("_ = System.Random.Shared;"));
    }

    [Fact]
    public void Subscribing_to_an_event_of_a_banned_type_is_reported()
    {
        AssertBannedOnLine5("T:System.Diagnostics.Process", InMethodTaking("System.Diagnostics.Process process", "process.Exited += (sender, arguments) => { };"));
    }

    [Fact]
    public void An_operator_of_a_banned_type_is_reported()
    {
        AssertBannedOnLine5("N:System.Threading", InMethodTaking("System.Threading.Tasks.ValueTask a, System.Threading.Tasks.ValueTask b", "_ = a == b;"));
    }

    [Fact]
    public void A_conversion_operator_of_a_banned_type_is_reported()
    {
        AssertBannedOnLine5("N:System.Reflection", InMethodTaking("System.Reflection.Metadata.TypeDefinitionHandle handle", "System.Reflection.Metadata.EntityHandle entity = handle;"));
    }

    [Fact]
    public void Typeof_a_banned_type_is_reported()
    {
        AssertBannedOnLine5("T:System.Random", Analysis.InMethod("_ = typeof(System.Random);"));
    }

    [Fact]
    public void An_array_of_a_banned_type_is_reported()
    {
        AssertBannedOnLine5("T:System.Random", Analysis.InMethod("_ = new System.Random[1];"));
    }

    [Fact]
    public void A_banned_type_as_a_type_argument_is_reported()
    {
        AssertBannedOnLine5("T:System.Random", Analysis.InMethod("_ = new System.Collections.Generic.List<System.Random>();"));
    }

    [Fact]
    public void A_banned_type_as_a_method_type_argument_is_reported()
    {
        AssertBannedOnLine5("T:System.Random", Analysis.InMethod("_ = System.Array.Empty<System.Random>();"));
    }

    [Fact]
    public void A_type_nested_in_a_banned_type_is_banned()
    {
        AssertBannedOnLine5("T:System.Environment", Analysis.InMethod("_ = System.Environment.SpecialFolder.Desktop;"));
    }

    [Fact]
    public void A_child_namespace_of_a_banned_namespace_is_banned()
    {
        AssertBannedOnLine5("N:System.Net", Analysis.InMethod("_ = new System.Net.Http.HttpClient();"));
    }

    [Fact]
    public void A_banned_base_type_is_reported()
    {
        var reported = Analysis.Run(
            """
            internal sealed class Snippet
                : System.Threading.IThreadPoolWorkItem
            {
                public void Execute() { }
            }
            """);

        var diagnostic = Assert.Single(reported);
        Assert.Equal(2, diagnostic.Line);
        Assert.Equal("N:System.Threading", diagnostic.Entry);
    }

    [Fact]
    public void A_banned_assembly_attribute_is_reported()
    {
        var reported = Analysis.Run(
            """
            [assembly: System.Reflection.AssemblyMetadata("a", "b")]
            """);

        var diagnostic = Assert.Single(reported);
        Assert.Equal(1, diagnostic.Line);
        Assert.Equal("N:System.Reflection", diagnostic.Entry);
    }

    [Fact]
    public void The_most_specific_entry_decides()
    {
        // System.Environment is banned as a whole, but TickCount has an entry of its own.
        AssertBannedOnLine5("P:System.Environment.TickCount", Analysis.InMethod("_ = System.Environment.TickCount;"));
    }

    [Fact]
    public void A_member_of_an_allowed_type_passes()
    {
        Assert.Empty(Analysis.Run(InMethodTaking("System.Threading.CancellationToken token", "_ = token.IsCancellationRequested;")));
    }

    [Fact]
    public void Generated_code_is_not_analyzed()
    {
        // The SDK generates the assembly's attributes, from System.Reflection, in such a file.
        var reported = Analysis.Run(
            """
            // <auto-generated/>
            [assembly: System.Reflection.AssemblyMetadata("a", "b")]
            """);

        Assert.Empty(reported);
    }

    private static void AssertBannedOnLine5(string entry, string source)
    {
        var diagnostic = Assert.Single(Analysis.Run(source));
        Assert.Equal(DeterminismAnalyzer.BannedSymbolId, diagnostic.Id);
        Assert.Equal(5, diagnostic.Line);
        Assert.Equal(entry, diagnostic.Entry);
    }

    /// <summary><paramref name="statement"/> on line 5, in a method taking <paramref name="parameters"/>.</summary>
    private static string InMethodTaking(string parameters, string statement) =>
        $$"""
        internal sealed class Snippet
        {
            internal void Run({{parameters}})
            {
                {{statement}}
            }
        }
        """;
}
