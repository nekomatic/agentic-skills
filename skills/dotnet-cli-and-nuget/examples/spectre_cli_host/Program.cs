using System.CommandLine;
using System.Runtime.InteropServices;
using Spectre.Console;

namespace Example.SpectreCli;

internal static class Program
{
    internal static async Task<int> Main(string[] args)
    {
        using var cts = new CancellationTokenSource();
        using PosixSignalRegistration sigTerm = PosixSignalRegistration.Create(
            PosixSignal.SIGTERM,
            context =>
            {
                context.Cancel = true;
                cts.Cancel();
            });

        IAnsiConsole console = AnsiConsole.Console;
        RootCommand root = InspectCommandBuilder.Build(console);
        ParseResult parseResult = root.Parse(args);
        parseResult.InvocationConfiguration.ProcessTerminationTimeout = TimeSpan.FromSeconds(5);

        try
        {
            return await parseResult.InvokeAsync(parseResult.InvocationConfiguration, cts.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            return 130;
        }
    }
}
