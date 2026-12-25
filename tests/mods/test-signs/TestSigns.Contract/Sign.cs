using Electronic.Contract;

namespace TestSigns.Contract;

/// <summary>A road sign: an item any mod may add.</summary>
public sealed record Sign(string Text, int Size, string? Colour, IReadOnlyList<SignMark> Marks);

/// <summary>Something painted on a sign, known by its name so that a mod may change one alone.</summary>
public sealed record SignMark(string Name, int Width);

public static class SignPoints
{
    public static readonly ExtensionPoint<Sign> Signs = new("signs");
}
