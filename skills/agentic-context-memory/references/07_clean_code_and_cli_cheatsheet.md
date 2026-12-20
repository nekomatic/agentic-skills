# Clean Code Craft & `System.CommandLine` CLI Reference

Distilled craft and `.NET 8--10` CLI reference patterns retained alongside
context and memory hygiene.

## Part 1: Clean Code Rules

### Naming

| Rule | Weak (`[-]`) | Strong (`[+]`) |
| --- | --- | --- |
| Intention-revealing | `d` | `elapsedTimeInDays` |
| Avoid disinformation | `accountList` (for a Map) | `accountsByName` |
| Meaningful distinctions | `a1`, `a2` | `source`, `destination` |
| Pronounceable | `genymdhms` | `generationTimestamp` |
| Searchable constants | `5` (magic literal) | `WORK_DAYS_PER_WEEK` |
| Clear grammar | `data()` / `Manager` | `fetchData()` / `AddressParser` |

### Functions, Comments & Error Handling

- **Small & single-level abstraction**: keep each function focused on one job
  and one abstraction level; do not mix high-level policy with HTML/SQL string
  assembly.
- **Command-Query Separation**: either mutate state *or* answer a question, not
  both silently (except explicit atomic upsert flags like `Found`/`Replaced`).
- **Few arguments**: prefer 0--2 parameters; bundle 3+ into a typed options
  record/object.
- **No hidden side effects**: avoid silent session initialization or global
  mutation inside predicate helpers.
- **Comments of intent**: explain *why* a non-obvious decision or warning
  exists. Delete redundant comments, journal headers, banner markers, and
  commented-out code (Git remembers).
- **Formatting**: organize files top-down like a newspaper (high-level entry
  points first, detail helpers below).

## Part 2: `System.CommandLine` CLI Cheatsheet (`.NET 8--10`)

- **Command structure**: use `RootCommand` with a clear description and group
  operations under focused `Command` subcommands rather than overloading root
  options.
- **Strongly-typed options**: prefer typed `Option` instances (`int`,
  `FileInfo`, `DirectoryInfo`, enums) over raw string options with manual
  parsing.
- **Aliases & defaults**: pair long (`--configuration`) and short (`-c`)
  aliases; mark mandatory flags `IsRequired = true` and supply default value
  factories for optional flags.
- **Validation**: attach `AddValidator` for range/existence checks and
  `FromAmong("Development", "Staging", "Production")` for fixed allowlists.
- **Global options**: register cross-cutting flags (`--verbose`,
  `--output-format`, `--no-color`) via `AddGlobalOption`.
- **Generic Host integration**: wire `System.CommandLine.Hosting` (`UseHost`)
  for DI, `IConfiguration`, and `ILogger` rather than manual service creation.
- **Middleware & defaults**: call `UseDefaults()` for `--help`, `--version`,
  parse errors, and typo suggestions; attach middleware for timing/logging.
- **Packaging as a `.NET` tool**: set `OutputType=Exe`,
  `TargetFramework=net8.0` (or `net9.0` / `net10.0`), `PackAsTool=true`, and
  `ToolCommandName` in the `.csproj`, then pack and install via `dotnet pack`
  and `dotnet tool install`.

Verify the exact `System.CommandLine` package version API (`beta` vs `GA`)
before copying handler method names (`SetHandler` vs `SetAction`), as handler
signatures evolved between `beta4` and later releases.
