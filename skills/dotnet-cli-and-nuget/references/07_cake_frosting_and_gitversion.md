# Build Automation: `Cake.Frosting` & `GitVersion` (.NET 8--10)

## Contents

- [1. `Cake.Frosting` vs `.cake` Scripting](#1-cakefrosting-vs-cake-scripting)
- [2. Minimal `Cake.Frosting` Task Host](#2-minimal-cakefrosting-task-host)
- [3. `GitVersion` Semantic Versioning (`GitVersion.yml`)](#3-gitversion-semantic-versioning-gitversionyml)
- [4. Integrating Version Variables & Build Safety](#4-integrating-version-variables--build-safety)

## 1. `Cake.Frosting` vs `.cake` Scripting

| Feature | `Cake.Frosting` | `.cake` Script (`Cake.Tool`) |
| --- | --- | --- |
| Project shape | Standard C# console `.csproj` | Script file with `#addin`/`#tool` directives |
| IDE / debug experience | Full IntelliSense, refactoring, breakpoints | Script DSL subset |
| Dependency pinning | Managed via `Directory.Packages.props` (CPM) | Inline `#addin` version comments |
| CI invocation | `dotnet run --project build/Build.csproj -- --target=Pack` | `dotnet cake build.cake --target=Pack` |

Prefer `Cake.Frosting` for multi-project production repositories that benefit
from typed context classes, DI, and centralized CPM version pinning.

## 2. Minimal `Cake.Frosting` Task Host

```csharp
using Cake.Common.Tools.DotNet;
using Cake.Common.Tools.DotNet.Build;
using Cake.Common.Tools.DotNet.Test;
using Cake.Core;
using Cake.Frosting;

internal static class BuildProgram
{
    internal static int Main(string[] args) =>
        new CakeHost()
            .UseContext<BuildContext>()
            .Run(args);
}

internal sealed class BuildContext(ICakeContext context) : FrostingContext(context)
{
    internal string Configuration { get; } =
        context.Arguments.HasArgument("configuration")
            ? context.Arguments.GetArgument("configuration")
            : "Release";
}

[TaskName("Build")]
internal sealed class BuildTask : FrostingTask<BuildContext>
{
    public override void Run(BuildContext context) =>
        context.DotNetBuild(".", new DotNetBuildSettings
        {
            Configuration = context.Configuration
        });
}

[TaskName("Test")]
[IsDependentOn(typeof(BuildTask))]
internal sealed class TestTask : FrostingTask<BuildContext>
{
    public override void Run(BuildContext context) =>
        context.DotNetTest(".", new DotNetTestSettings
        {
            Configuration = context.Configuration,
            NoBuild = true
        });
}
```

## 3. `GitVersion` Semantic Versioning (`GitVersion.yml`)

`GitVersion` calculates SemVer metadata deterministically from Git history,
branches, and tags (`MajorMinorPatch`, `SemVer`, `NuGetVersionV2`,
`InformationalVersion`). Pin `GitVersion.Tool` inside
`.config/dotnet-tools.json`.

```yaml
mode: ContinuousDelivery
assembly-versioning-scheme: MajorMinorPatch
assembly-file-versioning-scheme: MajorMinorPatch
tag-prefix: 'v'
major-version-bump-message: '\+semver:\s?(breaking|major)'
minor-version-bump-message: '\+semver:\s?(feature|minor)'
patch-version-bump-message: '\+semver:\s?(fix|patch)'
commit-message-incrementing: Enabled
branches:
  main:
    regex: ^main$
    increment: Patch
```

## 4. Integrating Version Variables & Build Safety

- Ensure CI performs a **full git history fetch** (`fetch-depth: 0`); shallow
  clones produce incorrect `GitVersion` calculations.
- Pass computed versions explicitly via MSBuild properties
  (`/p:Version=...`, `/p:InformationalVersion=...`) instead of rewriting
  `.csproj` files during CI.
- Never pass NuGet push API keys directly on command-line arguments; use OIDC
  Trusted Publishing or scoped environment variables.
