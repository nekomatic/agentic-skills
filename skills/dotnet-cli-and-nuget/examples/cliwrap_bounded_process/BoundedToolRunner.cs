using CliWrap;
using CliWrap.EventStream;
using CliWrap.Exceptions;

namespace Example.ProcessRunner;

internal sealed record ProcessOutcome(
    int ExitCode,
    IReadOnlyList<string> Lines,
    bool Truncated);

internal sealed class BoundedToolRunner(string workingDirectory, int maxOutputLines = 500)
{
    internal async Task<ProcessOutcome> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(executable))
        {
            throw new ArgumentException("Executable name is required.", nameof(executable));
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        Command command = Cli.Wrap(executable)
            .WithArguments(arguments)
            .WithWorkingDirectory(workingDirectory)
            .WithValidation(CommandResultValidation.None);

        var lines = new List<string>();
        bool truncated = false;
        int exitCode = -1;

        try
        {
            await foreach (CommandEvent cmdEvent in command.ListenAsync(timeoutCts.Token).ConfigureAwait(false))
            {
                switch (cmdEvent)
                {
                    case StandardOutputCommandEvent stdOut:
                        if (lines.Count < maxOutputLines)
                        {
                            lines.Add(stdOut.Text);
                        }
                        else
                        {
                            truncated = true;
                        }
                        break;

                    case StandardErrorCommandEvent stdErr:
                        if (lines.Count < maxOutputLines)
                        {
                            lines.Add($"[stderr] {stdErr.Text}");
                        }
                        else
                        {
                            truncated = true;
                        }
                        break;

                    case ExitedCommandEvent exited:
                        exitCode = exited.ExitCode;
                        break;
                }
            }
        }
        catch (CommandExecutionException ex)
        {
            return new ProcessOutcome(ex.ExitCode, [ex.Message], truncated);
        }

        return new ProcessOutcome(exitCode, lines, truncated);
    }
}
