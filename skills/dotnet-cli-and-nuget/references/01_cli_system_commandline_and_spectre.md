# `System.CommandLine` 2.0 GA & `Spectre.Console` (.NET 8--10)

## Contents

- [1. `System.CommandLine` 2.0 GA & Native AOT](#1-systemcommandline-20-ga--native-aot)
- [2. POSIX Signals & Semantic Exit Codes](#2-posix-signals--semantic-exit-codes)
- [3. `Spectre.Console` Safe Markup & `TestConsole`](#3-spectreconsole-safe-markup--testconsole)
- [4. `Spectre.Console.Cli` vs `System.CommandLine` Trade-Offs](#4-spectreconsolecli-vs-systemcommandline-trade-offs)
- [5. Anti-Patterns & Hardening Diffs](#5-anti-patterns--hardening-diffs)

## 1. `System.CommandLine` 2.0 GA & Native AOT

`System.CommandLine` `2.0 GA` (MIT) ships `IsAotCompatible=true` with no
reflection-based binding, making it the default choice for single-file Native
AOT `.NET 8--10` CLI tools.

- Define `RootCommand`, `Command`, `Option<T>`, and `Argument<T>` explicitly.
- Use `SetAction` with an async handler receiving `(ParseResult, CancellationToken)`.
- Inject `InvocationConfiguration.Output` and `InvocationConfiguration.Error`
  (`TextWriter`) so parallel unit tests never touch global `Console.Out`.

```csharp
using System.CommandLine;

internal static class CliBuilder
{
    internal static RootCommand BuildRoot(Func<FileInfo, TextWriter, CancellationToken, Task<int>> runAsync)
    {
        var inputOption = new Option<FileInfo>("--input")
        {
            Description = "Path to the input file.",
            Required = true
        };

        var root = new RootCommand("Validate project metadata.")
        {
            inputOption
        };

        root.SetAction(async (parseResult, ct) =>
        {
            FileInfo? file = parseResult.GetValue(inputOption);
            if (file is null || !file.Exists)
            {
                await parseResult.InvocationConfiguration.Error
                    .WriteLineAsync("Input file not found.")
                    .ConfigureAwait(false);
                return 2;
            }

            return await runAsync(file, parseResult.InvocationConfiguration.Output, ct)
                .ConfigureAwait(false);
        });

        return root;
    }
}
```

## 2. POSIX Signals & Semantic Exit Codes

| Exit Code | Meaning | Trigger |
| --- | --- | --- |
| `0` | Success | Command completed cleanly |
| `1` | Domain / validation failure | Business rule failed or lint error found |
| `2` | Usage / input error | Invalid flags, missing required option, bad path |
| `130` | Cancelled (`SIGINT` / `Ctrl+C`) | User or CI aborted execution |

Pair `InvocationConfiguration.ProcessTerminationTimeout` with
`PosixSignalRegistration.Create` for graceful `SIGTERM` / `SIGINT` shutdown
inside Linux containers.

```csharp
using System.Runtime.InteropServices;

internal static class SignalHelper
{
    internal static PosixSignalRegistration RegisterGracefulCancel(
        CancellationTokenSource cts) =>
        PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx =>
        {
            ctx.Cancel = true;
            cts.Cancel();
        });
}
```

## 3. `Spectre.Console` Safe Markup & `TestConsole`

Dynamic values (filenames, branch names, exception messages) can contain `[`
and `]`, which crash `AnsiConsole.Markup` or inject spoofed terminal styling.

- **Always** use `AnsiConsole.MarkupInterpolated($"...")` or
  `AnsiConsole.MarkupLineInterpolated($"...")` so interpolated holes are
  auto-escaped.
- If building a composite string separately, wrap every untrusted value with
  `Markup.Escape(value)`.
- Test console rendering deterministically with `Spectre.Console.Testing.TestConsole`
  (`IAnsiConsole`) instead of redirecting `Console.SetOut`.

```csharp
using Spectre.Console;

internal static class SafeConsoleOutput
{
    internal static void WriteStatus(IAnsiConsole console, string target, bool ok)
    {
        if (ok)
        {
            console.MarkupLineInterpolated($"[green]PASS[/] {target}");
        }
        else
        {
            console.MarkupLineInterpolated($"[red]FAIL[/] {target}");
        }
    }
}
```

## 4. `Spectre.Console.Cli` vs `System.CommandLine` Trade-Offs

| Attribute | `System.CommandLine` 2.0 GA | `Spectre.Console.Cli` |
| --- | --- | --- |
| License | MIT | MIT |
| Native AOT | `[+]` `IsAotCompatible=true` | `[-]` Reflection triggers `IL2104`/`IL3053` |
| Rich tables/progress | Pair with `Spectre.Console` | Built-in integration |
| Test isolation | `InvocationConfiguration.Output`/`Error` | `TestConsole` + command app |

## 5. Anti-Patterns & Hardening Diffs

```diff
- // [-] Allows [env:KEY=VAL] overrides & encourages secrets in argv
- rootCommand.Directives.Add(new EnvironmentVariablesDirective());
- // [-] Unescaped bracket injection in Spectre markup
- AnsiConsole.MarkupLine($"[red]Error: {userInput}[/]");
- // [-] Breaks parallel xUnit/TUnit tests
- Console.SetOut(new StringWriter());
+ // [+] Remove EnvironmentVariablesDirective; read secrets from env/keystore/stdin
+ // [+] Auto-escape dynamic holes via MarkupLineInterpolated
+ console.MarkupLineInterpolated($"[red]Error: {userInput}[/]");
+ // [+] Inject TextWriter or IAnsiConsole / TestConsole per invocation
```
