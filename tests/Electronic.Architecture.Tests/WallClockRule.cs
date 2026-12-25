using System.Text.RegularExpressions;

namespace Electronic.Architecture.Tests;

/// <summary>
/// Tests never wait on the wall clock (AGENTS.md): they advance simulated time or step the logic. A slow runner turns a
/// wall-clock wait into a failure that has nothing to do with the code.
/// </summary>
/// <remarks>Brought over from TestsDoNotWaitOnTheWallClockTests.cs in V1 (6502-builder, c25b817).</remarks>
internal static partial class WallClockRule
{
    /// <summary>
    /// The files, and the folders (ending with a slash), allowed to name the banned symbols, as paths from the root, each with
    /// its reason.
    /// </summary>
    public static readonly (string Path, string Reason)[] Allowed =
    [
        ("tests/Electronic.Architecture.Tests/WallClockRule.cs", "the rule names the banned symbols to look for them"),
        ("tests/Electronic.Architecture.Tests/WallClockRuleTests.cs", "its tests write them into faulty sources"),
        ("tests/Electronic.Analyzers.Tests/", "its tests name the banned members as data or as snippets to refuse"),
    ];

    public static IReadOnlyList<string> Faults(string root) =>
        [.. Repository.Files(root, "tests")
            .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .Where(path => !Allowed.Any(allowed => Covers(allowed.Path, path)))
            .SelectMany(path => FileFaults(root, path))];

    private static bool Covers(string allowed, string path) =>
        allowed.EndsWith('/') ? path.StartsWith(allowed, StringComparison.Ordinal) : path == allowed;

    [GeneratedRegex(
        @"Thread\.Sleep|Task\.Delay|DateTime\.(Now|UtcNow|Today)\b|DateTimeOffset\.(Now|UtcNow)\b|\bStopwatch\b|Environment\.TickCount|TimeProvider\.System\b")]
    private static partial Regex Banned();

    private static IEnumerable<string> FileFaults(string root, string path) =>
        File.ReadAllLines(Path.Combine(root, path))
            .Select((line, index) => (Line: line, Number: index + 1))
            .Where(line => Banned().IsMatch(line.Line))
            .Select(line => $"{path}:{line.Number}: a test does not wait on the wall clock: "
                + "advance simulated time or step the logic.");
}
