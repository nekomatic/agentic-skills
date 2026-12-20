# Classic VSSDK: Commands, Menus, and `.vsct` Command Tables

Commands in classic Visual Studio extensions split across two halves that must
match exactly: the declarative `.vsct` XML command table (compiled into
`Menus.ctmenu` and merged by `devenv.exe` at install time) and the runtime C#
handler registered during `AsyncPackage.InitializeAsync`.

## `.vsct` Structure Overview

A `.vsct` file contains these key sections inside `<CommandTable>`:

1. **Includes**: `<Extern href="stdidcmd.h"/>`, `<Extern href="vsshlids.h"/>`,
   `<Include href="KnownImageIds.vsct"/>`, and (with CVST) `<Include href="VSGlobals.vsct"/>`.
2. **`<Commands package="...">`**:
   - `<Menus>`: Submenus, `ToolWindowToolbar`, or `MenuController` split buttons.
   - `<Groups>`: Logical containers with a `priority` (lower appears earlier)
     and a `<Parent>` pointing to an existing VS menu or custom menu.
   - `<Buttons>`: Clickable commands referencing a `<Parent>` group, an `<Icon>`
     (prefer `ImageCatalogGuid` + `KnownMonikers` IDs over legacy bitmap strips),
     and `<Strings><ButtonText>...</ButtonText></Strings>`.
3. **`<VisibilityConstraints>`**: Optionally show/hide commands based on a
   `UIContext` GUID without forcing the package to load.
4. **`<KeyBindings>`**: Optional shortcut bindings bound to an editor scope
   (avoid overriding core Visual Studio chords).
5. **`<Symbols>`**: Maps symbolic names (`GuidSymbol` and `IDSymbol`) to exact
   GUIDs and hex IDs (`0x0100`, `0x0200`, etc.).

Remember to include `[ProvideMenuResource("Menus.ctmenu", 1)]` on your
`AsyncPackage` class; without it, Visual Studio compiles the `.vsct` resource
but never displays your menus or buttons.

## Registering Commands in C#

### Option A: `Community.VisualStudio.Toolkit` (`BaseCommand<T>`)

With CVST, decorate a `sealed` command class with `[Command(PackageIds.MyId)]`
and call `await this.RegisterCommandsAsync();` in `InitializeAsync` after
switching to the main thread (`CVST005` verifies this call exists!):

```csharp
[Command(PackageIds.ShowSummary)]
internal sealed class ShowSummaryCommand : BaseCommand<ShowSummaryCommand>
{
    protected override async Task ExecuteAsync(OleMenuCmdEventArgs e)
    {
        await Package.JoinableTaskFactory.SwitchToMainThreadAsync();
        await VS.StatusBar.ShowMessageAsync("Summary refreshed.");
    }

    protected override void BeforeQueryStatus(EventArgs e)
    {
        Command.Visible = true;
        Command.Enabled = true;
    }
}
```

Use `BeforeQueryStatus` strictly for fast, non-blocking visibility/enabled
checks. Never perform disk I/O, network calls, or async waits inside
`BeforeQueryStatus` -- Visual Studio invokes it repeatedly on the UI thread
whenever menus open.

### Option B: Raw `OleMenuCommandService`

When not using CVST, resolve `IMenuCommandService` via `GetServiceAsync`,
null-guard it (`VSSDK006`), create a `CommandID` matching the exact `.vsct` GUID
and ID, and attach an `OleMenuCommand` handler that delegates async work to
`package.JoinableTaskFactory.RunAsync(...).FileAndForget(...)`:

```csharp
var mcs = await package.GetServiceAsync(typeof(IMenuCommandService))
    as OleMenuCommandService;
if (mcs is null)
{
    return;
}

var id = new CommandID(PackageGuids.CommandSet, PackageIds.ShowSummary);
var cmd = new OleMenuCommand((_, _) =>
    package.JoinableTaskFactory
        .RunAsync(() => ExecuteAsync(package, package.DisposalToken))
        .FileAndForget("MyExt/Commands/ShowSummary"),
    id);
mcs.AddCommand(cmd);
```

Notice the handler is a synchronous `void` lambda that immediately hands the
`Task` to `JoinableTaskFactory.RunAsync` and `.FileAndForget(...)`. Do **not**
write `async (s, e) => ...` (`VSTHRD101`).

## Placement & Visibility Best Practices

- Place general commands under `Extensions.DefaultGroup` (or a dedicated menu
  parented there) instead of cluttering the top-level menu bar.
- For tool window toolbars, set `type="ToolWindowToolbar"` with
  `<CommandFlag>DefaultDocked</CommandFlag>` and assign `ToolBar = new CommandID(...)`
  on the `ToolWindowPane`.
- Add `<CommandFlag>DynamicVisibility</CommandFlag>` to buttons whose
  `Visible` state changes in `BeforeQueryStatus`.
- Add `<CommandFlag>TextChanges</CommandFlag>` when updating `Command.Text`
  dynamically at runtime.
- Keep `VSCommandTable.cs` synchronized with `VSCommandTable.vsct` (use the
  SynchronizeCommandTable / VSCT generator tooling in Visual Studio so GUID/ID
  mismatches cannot occur).

## Common Failure Modes

| Symptom | Likely Cause | Fix |
| --- | --- | --- |
| Menu never appears | Missing `[ProvideMenuResource("Menus.ctmenu", 1)]` | Add attribute matching `.csproj` `ResourceName` |
| Button visible but does nothing | Forgot `RegisterCommandsAsync()` or mismatched GUID/ID | Fix `CVST005` and verify `.vsct` `<Symbols>` |
| `devenv /RootSuffix Exp` shows stale menu | Cached pkgdef/ctmenu in Experimental Instance | Reset Exp instance or increment `.vsct` resource version |
| UI stutters opening menu | Heavy work inside `BeforeQueryStatus` | Cache state via background events; read field only |
