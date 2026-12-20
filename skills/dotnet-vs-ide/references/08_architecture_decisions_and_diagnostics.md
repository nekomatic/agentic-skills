# Architecture Decisions (ADR) and Sandbox / VSIX Diagnostics

Use this reference before starting a new Visual Studio IDE extension (to lock
in the hosting model via an ADR) and when troubleshooting `.vsix` installation
or Experimental Instance (`/RootSuffix Exp`) failures.

## Hosting Model ADR Template

Record these decisions before writing package or manifest boilerplate:

```markdown
# ADR-NNN: Visual Studio IDE Extension Hosting Model
- Status: Proposed | Accepted
- Target Host: Visual Studio 2022 (17.x) / Visual Studio 2026 (18.x) -- Windows C# only
- Chosen Model: Out-of-Proc (.NET 8/9/10) | Hybrid | Classic In-Proc (net472/net48)

## Context & API Inventory
- Required APIs (list each): <commands, editor text edit, MEF tagger, Solution Explorer, debugger>
- Available out-of-proc in VisualStudio.Extensibility?: <yes / partial / no>
- UI requirement: <RemoteUserControl | WPF ToolWindowPane | DialogPage>

## Decision & Trade-Offs
- Why this model: <1-2 sentences>
- Accepted downsides: <restart required / dual-host complexity / API limitation>

## Mandatory Guardrails
- Threading: Zero .Result/.Wait/async void; SwitchToMainThreadAsync + FileAndForget.
- Startup: No eager ProvideAutoLoad(NoSolution); BackgroundLoad + narrow UIContextRules.
- Lifetime: Null-checked GetServiceAsync; unsubscribe events; dispose brokered proxies.
- Analyzers: VSTHRD, VSSDK (001-010, 012), and CVST (001-010) enabled as CI errors.
```

## Decision Drivers Checklist

- Choose **Out-of-Proc** when all needed APIs exist in
  `VisualStudio.Extensibility` (`Commands`, `Editor` snapshots/edits,
  `OutputWindow`, `Documents`, `Workspaces`, `RemoteUserControl`,
  `Diagnostics`).
- Choose **Hybrid** only when migrating gradually or isolating a narrow legacy
  COM/`EnvDTE`/`IVs*` call behind `[ProvideBrokeredServiceHubService]`.
- Choose **Classic In-Proc** when deep MEF editor adornments, custom language
  services, custom Solution Explorer filters, or rich Win32/WPF tool windows
  are core to the extension.

## Experimental Instance (`/RootSuffix Exp`) Debugging

Visual Studio isolates extension debugging in the Experimental Instance so
broken extensions never corrupt your daily IDE profile:

```powershell
# Launch the Experimental Instance directly
& "$env:ProgramFiles\Microsoft Visual Studio\2022\Community\Common7\IDE\devenv.exe" /RootSuffix Exp

# Capture detailed package load, MEF, and pkgdef errors to ActivityLog.xml
& "$env:ProgramFiles\Microsoft Visual Studio\2022\Community\Common7\IDE\devenv.exe" /RootSuffix Exp /Log

# Reset a corrupted Experimental Instance cache
& "$env:ProgramFiles\Microsoft Visual Studio\2022\Community\Common7\IDE\CreateExpInstance.exe" /Reset /VSInstance=17.0 /RootSuffix=Exp
```

Inspect `%APPDATA%\Microsoft\VisualStudio\17.0_<id>Exp\ActivityLog.xml`
(replace `17.0` with `18.0` on VS 2026) when a package fails to load or a tool
window shows "An error occurred loading this tool window."

## Common `.vsix` & `VSIXInstaller` Troubleshooting

| Symptom | Root Cause | Diagnostic & Fix |
| --- | --- | --- |
| `VSIXInstaller`: "not installable on any currently installed products" | Wrong `InstallationTarget` `Version` range or missing `<ProductArchitecture>` | Add `amd64` / `arm64` and widen/fix `[17.0, 19.0)` range only for tested versions |
| Missing prerequisite error on install | Missing `<Prerequisite Id="Microsoft.VisualStudio.Component.CoreEditor" ... />` | Declare required VS workload/component prerequisites |
| Package loads in debug but not in release | Missing `<Asset Type="Microsoft.VisualStudio.VsPackage" Path="\|%CurrentProject%;PkgdefProjectOutputGroup\|" />` | Verify `GeneratePkgDefFile=true` and VSIX assets |
| MEF tagger or listener silently ignored | Missing `<Asset Type="Microsoft.VisualStudio.MefComponent" ... />` or stale MEF cache | Add MEF asset; inspect `ComponentModelCache` errors in `ActivityLog.xml` |
| Command shows old icon/text after rebuild | Stale `.vsct` merged command cache | Increment `[ProvideMenuResource("Menus.ctmenu", N)]` or reset Exp instance |
| `SetSite failed` on startup | Exception in `InitializeAsync` or missing assembly binding redirect | Check `ActivityLog.xml` inner exception; avoid heavy constructor logic |
| Options page crashes on open | Missing `[ComVisible(true)]` on `DialogPage` (`CVST002`) | Add `[ComVisible(true)]` and confirm `[ProvideOptionPage]` type |
| "Extension caused VS to hang" Gold Bar | UI-thread blocking or eager `NoSolution` auto-load | Profile with `JTF`; remove eager `[ProvideAutoLoad]` |

## Diagnosing Out-of-Proc Extensions

- Inspect `TraceSource` output in Visual Studio's extension host logs (found in
  the VS user temp / `ServiceHub` logs directory).
- Confirm the `.csproj` produces a valid out-of-proc VSIX with
  `.vsextension/extension.json` metadata rather than a legacy `.pkgdef`.
- Verify `ActivationConstraint` regexes match active editor content types;
  overly strict patterns silently hide commands instead of throwing errors.
