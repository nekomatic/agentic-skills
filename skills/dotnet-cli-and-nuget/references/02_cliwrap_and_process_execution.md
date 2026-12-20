# `CliWrap` & Safe External Process Execution (.NET 8--10)

## Contents

- [1. Safe Argument Building & Execution](#1-safe-argument-building--execution)
- [2. Streaming vs Buffered Output](#2-streaming-vs-buffered-output)
- [3. Piping, Stdin & Environment Isolation](#3-piping-stdin--environment-isolation)
- [4. Cancellation, Timeouts & Error Handling](#4-cancellation-timeouts--error-handling)
- [5. Checklist](#5-checklist)

## 1. Safe Argument Building & Execution

`CliWrap` (MIT) wraps `System.Diagnostics.Process` in an immutable, async-first
command model. Always pass arguments via the `string[]` overload (or
`args => args.Add(...)`) so spaces, quotes, and special characters are escaped
safely without shell interpretation.

```csharp
using CliWrap;
using CliWrap.Buffered;

internal sealed class GitStatusClient(string workingDirectory)
{
    private Command BaseCommand => Cli.Wrap("git")
        .WithWorkingDirectory(workingDirectory)
        .WithValidation(CommandResultValidation.ZeroExitCode);

    internal async Task<string> GetCurrentBranchAsync(CancellationToken ct)
    {
        BufferedCommandResult result = await BaseCommand
            .WithArguments(["branch", "--show-current"])
            .ExecuteBufferedAsync(ct)
            .ConfigureAwait(false);
        return result.StandardOutput.Trim();
    }
}
```

## 2. Streaming vs Buffered Output

- Use `ExecuteBufferedAsync` **only** when output is strictly bounded (small
  status queries, version checks).
- For verbose builds, tests, or untrusted tools that may emit megabytes of
  output, stream line-by-line via `ListenAsync` (`CliWrap.EventStream`) or
  pipe directly to a bounded `Stream` / `PipeTarget.ToFile`.

```csharp
using CliWrap;
using CliWrap.EventStream;

internal static class StreamingRunner
{
    internal static async Task<int> RunWithLineCapAsync(
        string executable,
        IReadOnlyList<string> args,
        string workingDirectory,
        int maxLines,
        Func<string, bool, ValueTask> onLine,
        CancellationToken ct)
    {
        Command cmd = Cli.Wrap(executable)
            .WithArguments(args)
            .WithWorkingDirectory(workingDirectory)
            .WithValidation(CommandResultValidation.None);

        int lineCount = 0;
        int exitCode = -1;

        await foreach (CommandEvent evt in cmd.ListenAsync(ct).ConfigureAwait(false))
        {
            switch (evt)
            {
                case StandardOutputCommandEvent stdOut when lineCount++ < maxLines:
                    await onLine(stdOut.Text, false).ConfigureAwait(false);
                    break;
                case StandardErrorCommandEvent stdErr when lineCount++ < maxLines:
                    await onLine(stdErr.Text, true).ConfigureAwait(false);
                    break;
                case ExitedCommandEvent exited:
                    exitCode = exited.ExitCode;
                    break;
            }
        }

        return exitCode;
    }
}
```

## 3. Piping, Stdin & Environment Isolation

- Chain processes directly with `cmdA | cmdB` instead of buffering intermediate
  stdout in memory.
- Provide stdin via `PipeSource.FromString` / `FromFile` / `FromStream` (avoid
  passing sensitive tokens on command-line arguments).
- Use `WithEnvironmentVariables(env => env.Set("KEY", "VAL"))` for per-command
  overrides; never mutate global `Environment.SetEnvironmentVariable`.
- Merge console and log file output with `PipeTarget.Merge(...)`.

## 4. Cancellation, Timeouts & Error Handling

- Create a linked `CancellationTokenSource` with `CancelAfter(timeout)` and
  pass both graceful and forceful tokens where child processes handle `SIGINT`
  before `SIGKILL`.
- Catch `CommandExecutionException` explicitly to surface `ExitCode` and
  structured diagnostics; use `CommandResultValidation.None` only when non-zero
  exit codes are expected control-flow values (such as `git diff --exit-code`).

## 5. Checklist

- `[+]` Pass argument arrays (`WithArguments(["arg1", "arg2"])`), never raw interpolated strings.
- `[+]` Set `WithWorkingDirectory` explicitly.
- `[+]` Stream unbounded output via `ListenAsync` or bounded `PipeTarget`.
- `[+]` Enforce explicit timeout `CancellationToken` on every external process.
- `[-]` Never pass passwords or tokens in CLI flags (use stdin or scoped env vars).
- `[-]` Never invoke `cmd.exe /c` or `sh -c` with untrusted user input.
