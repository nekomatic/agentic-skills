using System.CommandLine;
using Spectre.Console;

namespace Example.SpectreCli;

internal static class InspectCommandBuilder
{
    internal static RootCommand Build(IAnsiConsole console)
    {
        var pathOption = new Option<string>("--path")
        {
            Description = "Target directory path to inspect.",
            Required = true
        };

        var root = new RootCommand("Inspect a target directory safely.")
        {
            pathOption
        };

        root.SetAction(async (parseResult, ct) =>
        {
            ct.ThrowIfCancellationRequested();
            string? targetPath = parseResult.GetValue(pathOption);
            if (string.IsNullOrWhiteSpace(targetPath) || !Directory.Exists(targetPath))
            {
                await parseResult.InvocationConfiguration.Error
                    .WriteLineAsync("Target directory does not exist.")
                    .ConfigureAwait(false);
                return 2;
            }

            int fileCount = Directory.EnumerateFiles(targetPath).Count();
            console.MarkupLineInterpolated($"[green]OK[/] {targetPath}: {fileCount} file(s)");
            return 0;
        });

        return root;
    }
}
