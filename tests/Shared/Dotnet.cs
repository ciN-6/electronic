using System.Diagnostics;
using System.Text;

namespace Electronic.Tests;

/// <summary>Runs <c>dotnet</c>, the one the tests run on.</summary>
internal static class Dotnet
{
    public static async Task<(int ExitCode, string Output, string Errors)> Run(
        string workingDirectory, params string[] arguments)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        var cancellation = TestContext.Current.CancellationToken;
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(cancellation);
        var errors = process.StandardError.ReadToEndAsync(cancellation);
        await process.WaitForExitAsync(cancellation);

        return (process.ExitCode, await output, await errors);
    }

    /// <summary>A command that builds, such as <c>build</c> or <c>publish</c>.</summary>
    // No build server nor reused node: nothing keeps running, nor holds the folder.
    public static Task<(int ExitCode, string Output, string Errors)> Build(
        string workingDirectory, string command, params string[] arguments) =>
        Run(workingDirectory,
            [command, .. arguments, "--disable-build-servers", "-nodeReuse:false", "-p:UseSharedCompilation=false"]);
}
