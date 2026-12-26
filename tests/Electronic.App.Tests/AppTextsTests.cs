using System.Reflection;
using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.App.Tests;

/// <summary>The English texts of the program say every message of the host.</summary>
public sealed class AppTextsTests
{
    private static readonly IReadOnlyDictionary<string, string> English = AppTexts.Read(TextFile);

    // Copied to the output of the program, and so of its tests.
    private static string TextFile => AppTexts.File(AppContext.BaseDirectory);

    // By reflection: a message added without a text fails here.
    public static TheoryData<string> Messages =>
        new(Methods().Select(method => $"{method.DeclaringType!.FullName}:{method.Name}"));

    [Theory]
    [MemberData(nameof(Messages))]
    public void Each_message_of_the_host_has_a_text_with_its_arguments(string method)
    {
        var message = Make(Methods().Single(m => $"{m.DeclaringType!.FullName}:{m.Name}" == method));

        Assert.True(English.TryGetValue(message.Key, out var text), message.Key + " has no text.");
        Assert.Equal(
            message.Arguments.Select(argument => argument.Name).Order(StringComparer.Ordinal),
            MessageFormatter.Placeholders(text).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Every_message_of_the_host_is_found()
    {
        Assert.True(Methods().Length > 50);
    }

    private static MethodInfo[] Methods() =>
        [.. new[]
        {
            "Electronic.Host.Mods.ModMessages", "Electronic.Host.PartMessages", "Electronic.Host.Builds.BuildMessages",
            "Electronic.Host.Logic.LogicMessages", "Electronic.Host.Saves.SaveMessages",
        }
            .SelectMany(type => typeof(LoadedMods).Assembly.GetType(type, throwOnError: true)!
                .GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(method => method.ReturnType == typeof(Message))];

    private static Message Make(MethodInfo method) => (Message)method.Invoke(null, [.. method.GetParameters().Select(
        parameter => parameter.ParameterType == typeof(string) ? "x"
            : parameter.ParameterType == typeof(int) ? 1
            : parameter.ParameterType == typeof(IEnumerable<string>) ? new[] { "x" }
            : parameter.ParameterType == typeof(Message) ? (object)new Message("x")
            : throw new NotSupportedException($"{method.Name}: no value for {parameter.ParameterType}."))])!;
}
