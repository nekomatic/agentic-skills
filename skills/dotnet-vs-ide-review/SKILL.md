---
name: dotnet-vs-ide-review
description: >-
  Read-only Pass 2 PR critic emitting BLOCK, CONCERNS, or CLEAN verdicts with
  inline unified diffs for Visual Studio IDE C# extension pull requests. Audits
  hosting model trade-offs, UI-thread deadlocks, background loading compliance,
  event/proxy leaks, WPF theme safety, DialogPage COM visibility, and analyzer
  suppressions without modifying files. USE FOR: two-pass code reviews and PR
  audits of Visual Studio IDE extensions. DO NOT USE FOR: VS Code TypeScript
  extensions, ASP.NET Core reviews, automated JSON CLI scanning, or scaffolding
  new extension features from scratch.
license: MIT
allowed-tools: Read Grep Glob
compatibility: "Visual Studio IDE (Community/Pro/Enterprise, Windows) C# extensions (net8.0/net9.0/net10.0 out-of-proc, net472/net48 in-proc; excludes VS Code and post-.NET 10 previews); read-only Pass 2 audit"
metadata:
  style: review
  domain: visualstudio-ide-extensions
  scope: platform-specific
  read-only: "true"
---

# Visual Studio IDE C# Extensions Two-Pass Critic

Read-only two-pass PR reviewer for **Visual Studio IDE (Community, Pro,
Enterprise on Windows) C# extensions** -- strictly zero VS Code scope. Covers
out-of-proc `VisualStudio.Extensibility` (`net8.0`/`net9.0`/`net10.0`), hybrid
(`RequiresInProcessHosting = true`), and classic in-proc `VSSDK` /
`Community.VisualStudio.Toolkit` (`net472`/`net48`).

## Core Safety & Read-Only Rules

1. **MUST NOT modify repository files** unless explicitly asked to apply a specific diff.
2. **No execution**: Use `Read`, `Grep`, and `Glob` only. Never invoke `msbuild`, `dotnet`, or `devenv.exe`.
3. **Strict `.NET <= 10` cap**: Flag any post-`.NET 10` target moniker.
4. **Full rubric**: Load [references/audit-rubric.md](references/audit-rubric.md) before finalizing Pass 1 and Pass 2.

## Two-Pass Review Protocol

### Pass 1 -- Defect Scan

- Inspect `Extension` / `AsyncPackage` / `ToolkitPackage`, `.vsct` command
  wiring, `[ProvideAutoLoad]` / `[ProvideUIContextRule]`,
  `JoinableTaskFactory` / `SwitchToMainThreadAsync`, `GetServiceAsync`,
  `ProfferBrokeredService`, `DialogPage` / `BaseOptionPage<T>`,
  `BaseToolWindow<T>` / `RemoteUserControl`, WPF XAML theme brushes,
  `VS.Events` / editor subscriptions, and analyzer packages (`VSTHRD`, `VSSDK`,
  `CVST`).
- Record hits matching the numbered rules in
  [references/audit-rubric.md](references/audit-rubric.md) with severity
  (`BLOCK` / `CONCERNS` / `INFO`), exact `file:line`, and evidence.

### Pass 2 -- Verification & Minimal Diff Proposal

- Check compensating controls: out-of-proc `VisualStudio.Extensibility`,
  `AllowsBackgroundLoading = true`, `PackageAutoLoadFlags.BackgroundLoad` with
  narrow `UIContextRules`, `FileAndForget`, `IDisposable` unsubscribe /
  brokered proxy cleanup, and `RequiresInProcessHosting = true` justified by
  legacy `IVs*`/COM/MEF APIs.
- Emit verdict (`BLOCK` / `CONCERNS` / `CLEAN`) and minimal unified diffs
  inline without editing disk.

## Output Contract

```markdown
## Visual Studio IDE Extension Verdict: BLOCK | CONCERNS | CLEAN
- Scope: <files reviewed>
- Hosting Model: <VisualStudio.Extensibility out-of-proc | Hybrid in-proc | Classic AsyncPackage>

| # | Severity | Rule | Location | Evidence | Verified Fix |
| --- | --- | --- | --- | --- | --- |
| 1 | BLOCK | UI-Thread Blocking | `MyPackage.cs:24` | Calls `.Result` on `GetServiceAsync` | `await GetServiceAsync` + `SwitchToMainThreadAsync` |

### Minimal Diff Proposals
(concise fenced `diff` blocks for BLOCK / CONCERNS only)

### False Positives Filtered (Pass 2)
- <narrow `UIContextRules` `[ProvideAutoLoad]` scoped to a custom file extension kept and why>
```

## Top High-Signal Checks

| Rule | Severity | What Triggers It | Required Replacement |
| --- | --- | --- | --- |
| UI-Thread Blocking | `BLOCK` | `.Result`/`.Wait()`/`.GetResult()`, `async void`, blocking MEF ctor (`VSSDK008`) | `JoinableTaskFactory`, `SwitchToMainThreadAsync`, `FileAndForget` |
| Sync Package / Bg Load | `BLOCK` | Sync `Package` or `AsyncPackage` missing `AllowsBackgroundLoading = true` | Out-of-proc `Extension` or `AsyncPackage` + `AllowsBackgroundLoading = true` |
| Post-.NET 10 TFM | `BLOCK` | Post-.NET 10 target moniker in extension `.csproj` | Pin `net8.0`/`net9.0`/`net10.0` (or `net472`/`net48` in-proc) |
| Eager Auto-Load | `CONCERNS` | `[ProvideAutoLoad]` on `NoSolution` / `ShellInitialized` without narrow rule | On-demand loading or `BackgroundLoad` + narrow `[ProvideUIContextRule]` |
| Options & Commands | `CONCERNS` | Missing `[ComVisible(true)]` on `DialogPage`/`BaseOptionPage`, dead `.vsct` cmds (`CVST002`/`005`) | Add `[ComVisible(true)]` and call `RegisterCommandsAsync()` |
| Service & Event Leaks | `CONCERNS` | Unguarded `GetServiceAsync`, undisposed brokered proxy, leaked `VS.Events`/editor handlers | Null-guard services, dispose proxies in `finally`, unsubscribe in `Dispose` |
| WPF Theme Hardcoding | `CONCERNS` | Hardcoded Light/Dark hex or named colors in tool window XAML | `toolkit:Themes.UseVsTheme="True"` or `DynamicResource` `VsBrushes`/`VsColors` |
| Missing Analyzer Triad | `CONCERNS` | Missing `VSTHRD001`--`200`, `VSSDK001`--`010`/`012`, `CVST001`--`010`, or unapproved `#pragma` | Enable full analyzer triad with CI errors and review suppressions |
