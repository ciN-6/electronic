using Microsoft.CodeAnalysis;

namespace Electronic.Analyzers.Tests;

/// <summary>
/// Every entry of the embedded lists is covered by a snippet, and resolves to a symbol: a typo
/// would otherwise ban or allow nothing, silently.
/// </summary>
public sealed class SymbolListTests
{
    /// <summary>For each banned entry, a use of it: the snippet and the line it is on.</summary>
    public static TheoryData<string, string, int> BannedUses => new()
    {
        // Unseeded randomness
        { "T:System.Random", Analysis.InMethod("_ = new System.Random();"), 5 },
        { "T:System.Security.Cryptography.RandomNumberGenerator", Analysis.InMethod("_ = System.Security.Cryptography.RandomNumberGenerator.GetInt32(10);"), 5 },
        { "M:System.Guid.NewGuid", Analysis.InMethod("_ = System.Guid.NewGuid();"), 5 },
        { "M:System.Guid.CreateVersion7", Analysis.InMethod("_ = System.Guid.CreateVersion7();"), 5 },
        { "M:System.Guid.CreateVersion7(System.DateTimeOffset)", Analysis.InMethod("_ = System.Guid.CreateVersion7(default);"), 5 },
        { "T:System.HashCode", Analysis.InMethod("_ = System.HashCode.Combine(1, 2);"), 5 },
        { "M:System.String.GetHashCode", Analysis.InMethod("_ = \"a\".GetHashCode();"), 5 },
        { "M:System.String.GetHashCode(System.StringComparison)", Analysis.InMethod("_ = \"a\".GetHashCode(System.StringComparison.Ordinal);"), 5 },
        { "M:System.String.GetHashCode(System.ReadOnlySpan{System.Char})", Analysis.InMethod("_ = string.GetHashCode(System.MemoryExtensions.AsSpan(\"a\"));"), 5 },
        { "M:System.String.GetHashCode(System.ReadOnlySpan{System.Char},System.StringComparison)", Analysis.InMethod("_ = string.GetHashCode(System.MemoryExtensions.AsSpan(\"a\"), System.StringComparison.Ordinal);"), 5 },

        // Wall-clock time
        { "P:System.DateTime.Now", Analysis.InMethod("_ = System.DateTime.Now;"), 5 },
        { "P:System.DateTime.UtcNow", Analysis.InMethod("_ = System.DateTime.UtcNow;"), 5 },
        { "P:System.DateTime.Today", Analysis.InMethod("_ = System.DateTime.Today;"), 5 },
        { "P:System.DateTimeOffset.Now", Analysis.InMethod("_ = System.DateTimeOffset.Now;"), 5 },
        { "P:System.DateTimeOffset.UtcNow", Analysis.InMethod("_ = System.DateTimeOffset.UtcNow;"), 5 },
        { "P:System.Environment.TickCount", Analysis.InMethod("_ = System.Environment.TickCount;"), 5 },
        { "P:System.Environment.TickCount64", Analysis.InMethod("_ = System.Environment.TickCount64;"), 5 },
        { "T:System.Diagnostics.Stopwatch", Analysis.InMethod("_ = System.Diagnostics.Stopwatch.GetTimestamp();"), 5 },
        { "P:System.TimeProvider.System", Analysis.InMethod("_ = System.TimeProvider.System;"), 5 },

        // Files, the console and the process
        { "N:System.IO", Analysis.InMethod("_ = System.IO.File.Exists(\"a\");"), 5 },
        { "T:System.Console", Analysis.InMethod("System.Console.WriteLine();"), 5 },
        { "T:System.Environment", Analysis.InMethod("_ = System.Environment.ProcessorCount;"), 5 },
        { "T:System.Diagnostics.Process", Analysis.InMethod("_ = System.Diagnostics.Process.GetCurrentProcess();"), 5 },

        // Network
        { "N:System.Net", Analysis.InMethod("_ = System.Net.Dns.GetHostName();"), 5 },

        // Threads
        { "N:System.Threading", Analysis.InMethod("System.Threading.Thread.Sleep(1);"), 5 },
        { "N:System.Timers", Analysis.InMethod("_ = new System.Timers.Timer();"), 5 },
        { "T:System.ThreadStaticAttribute", Analysis.InClass("[System.ThreadStatic] private static readonly int Field = 1;"), 3 },

        // Ways around the checks
        { "N:System.Reflection", Analysis.InMethod("_ = System.Reflection.Assembly.GetExecutingAssembly();"), 5 },
        { "M:System.Type.GetType(System.String)", Analysis.InMethod("_ = System.Type.GetType(\"A\");"), 5 },
        { "M:System.Type.GetType(System.String,System.Boolean)", Analysis.InMethod("_ = System.Type.GetType(\"A\", false);"), 5 },
        { "M:System.Type.GetType(System.String,System.Boolean,System.Boolean)", Analysis.InMethod("_ = System.Type.GetType(\"A\", false, false);"), 5 },
        { "T:System.Activator", Analysis.InMethod("_ = System.Activator.CreateInstance<Snippet>();"), 5 },
        { "T:System.Runtime.InteropServices.DllImportAttribute", Analysis.InClass("[System.Runtime.InteropServices.DllImport(\"a\")] private static extern void Native();"), 3 },
        { "T:System.Runtime.InteropServices.LibraryImportAttribute", Analysis.InClass("[System.Runtime.InteropServices.LibraryImport(\"a\")] static partial void Native();"), 3 },
        { "T:System.Runtime.InteropServices.NativeLibrary", Analysis.InMethod("_ = System.Runtime.InteropServices.NativeLibrary.GetMainProgramHandle();"), 5 },
        { "T:System.GC", Analysis.InMethod("System.GC.Collect();"), 5 },
        { "T:System.AppDomain", Analysis.InMethod("_ = System.AppDomain.CurrentDomain;"), 5 },
    };

    /// <summary>For each allowed entry, a use of it that must pass.</summary>
    public static TheoryData<string, string> AllowedUses => new()
    {
        { "T:System.Threading.CancellationToken", Analysis.InMethod("_ = System.Threading.CancellationToken.None;") },
        { "T:System.IO.Stream", Analysis.InMethod("_ = System.IO.Stream.Null;") },
        { "T:System.IO.MemoryStream", Analysis.InMethod("_ = new System.IO.MemoryStream();") },
        { "T:System.IO.BinaryReader", Analysis.InMethod("_ = new System.IO.BinaryReader(System.IO.Stream.Null);") },
        { "T:System.IO.BinaryWriter", Analysis.InMethod("_ = new System.IO.BinaryWriter(System.IO.Stream.Null);") },
        { "T:System.IO.SeekOrigin", Analysis.InMethod("_ = System.IO.SeekOrigin.Begin;") },
        { "T:System.IO.IOException", Analysis.InMethod("_ = new System.IO.IOException();") },
        { "T:System.IO.EndOfStreamException", Analysis.InMethod("_ = new System.IO.EndOfStreamException();") },
        { "T:System.IO.InvalidDataException", Analysis.InMethod("_ = new System.IO.InvalidDataException();") },
    };

    [Theory]
    [MemberData(nameof(BannedUses))]
    public void A_banned_entry_is_reported_on_the_line_that_uses_it(string entry, string source, int line)
    {
        var reported = Analysis.Run(source);

        var diagnostic = Assert.Single(reported);
        Assert.Equal(DeterminismAnalyzer.BannedSymbolId, diagnostic.Id);
        Assert.Equal(line, diagnostic.Line);
        Assert.Equal(entry, diagnostic.Entry);
    }

    [Theory]
    [MemberData(nameof(AllowedUses))]
    public void An_allowed_entry_passes_inside_its_banned_namespace(string entry, string source)
    {
        Assert.NotEmpty(entry);
        Assert.Empty(Analysis.Run(source));
    }

    [Fact]
    public void Every_banned_entry_has_a_snippet()
    {
        var covered = BannedUses.Select(row => row.Data.Item1).Order(StringComparer.Ordinal);

        Assert.Equal(SymbolLists.Banned.Select(entry => entry.DocumentationId).Order(StringComparer.Ordinal), covered);
    }

    [Fact]
    public void Every_allowed_entry_has_a_snippet()
    {
        var covered = AllowedUses.Select(row => row.Data.Item1).Order(StringComparer.Ordinal);

        Assert.Equal(SymbolLists.Allowed.Select(entry => entry.DocumentationId).Order(StringComparer.Ordinal), covered);
    }

    [Fact]
    public void Every_entry_resolves_to_a_symbol()
    {
        var compilation = Analysis.Compile("");

        var unresolved = SymbolLists.Banned.Concat(SymbolLists.Allowed)
            .Select(entry => entry.DocumentationId)
            .Where(id => DocumentationCommentId.GetSymbolsForDeclarationId(id, compilation).IsEmpty);

        Assert.Empty(unresolved);
    }

    [Fact]
    public void Every_banned_entry_names_what_to_do_instead()
    {
        Assert.All(SymbolLists.Banned, entry => Assert.NotEmpty(entry.Reason));
    }

    [Fact]
    public void Wall_clock_time_points_at_simulated_time()
    {
        var diagnostic = Assert.Single(Analysis.Run(Analysis.InMethod("_ = System.DateTime.Now;")));

        Assert.Equal(
            "'System.DateTime.Now' is banned in parts and the engine: use simulated time (Pins.Now in a chip)",
            diagnostic.Message);
    }

    [Fact]
    public void Randomness_points_at_the_random_source_drawn_from_the_seed()
    {
        var diagnostic = Assert.Single(Analysis.Run(Analysis.InMethod("_ = new System.Random();")));

        Assert.Equal(
            "'System.Random' is banned in parts and the engine: use the random source drawn from the seed (Pins.Random in a chip)",
            diagnostic.Message);
    }
}
