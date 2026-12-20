# Out-of-Proc `VisualStudio.Extensibility` (`.NET 8/9/10`)

`VisualStudio.Extensibility` is the modern out-of-process Visual Studio IDE
extension model. Extensions execute in an isolated `.NET 8`, `.NET 9`, or
`.NET 10` worker process and communicate with `devenv.exe` over async JSON-RPC.
Extension crashes cannot take down Visual Studio, and extensions can install or
update without restarting the IDE.

## Contents

- [Extension Entrypoint & DI](#extension-entrypoint--di)
- [Commands & Activation Constraints](#commands--activation-constraints)
- [Remote Editor Snapshots & Edits](#remote-editor-snapshots--edits)
- [Remote UI (`RemoteUserControl`)](#remote-ui-remoteusercontrol)
- [Diagnostics, Logging, and Hybrid Opt-In](#diagnostics-logging-and-hybrid-opt-in)

## Extension Entrypoint & DI

Every out-of-proc extension defines one class inheriting
`Microsoft.VisualStudio.Extensibility.Extension` decorated with
`[VisualStudioContribution]`.

- Override `ExtensionConfiguration` to declare `Metadata` (`id`, `version`,
  `publisherName`, `displayName`, `description`).
- Override `InitializeServices(IServiceCollection serviceCollection)` to
  register application services using standard
  `Microsoft.Extensions.DependencyInjection` (`AddSingleton`, `AddTransient`).
- Always call `base.InitializeServices(serviceCollection)`.
- Prefer constructor injection (such as `TraceSource` for logging) instead of
  static global service locators.

```csharp
[VisualStudioContribution]
public sealed class MetricsExtension : Extension
{
    public override ExtensionConfiguration ExtensionConfiguration => new()
    {
        Metadata = new(
            id: "Contoso.MetricsExtension.9f12a8b1-4e7c-4d21-9b30-1a2b3c4d5e6f",
            version: ExtensionAssemblyVersion,
            publisherName: "Contoso",
            displayName: "Document Metrics Extension",
            description: "Inserts and inspects document metrics out-of-proc."),
    };

    protected override void InitializeServices(IServiceCollection serviceCollection)
    {
        serviceCollection.AddSingleton<IMetricsFormatter, MetricsFormatter>();
        base.InitializeServices(serviceCollection);
    }
}
```

## Commands & Activation Constraints

Decorate subclasses of `Microsoft.VisualStudio.Extensibility.Commands.Command`
with `[VisualStudioContribution]`. No `.vsct` XML file is needed:

- Override `CommandConfiguration` specifying display name (prefer localized
  `"%ResourceKey%"` strings from `.vsextension/string-resources.json`),
  `Placements` (e.g., `[CommandPlacement.KnownPlacements.ExtensionsMenu]`),
  optional `Icon`, and `VisibleWhen` / `EnabledWhen` using
  `ActivationConstraint`.
- Use `ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorContentType, ".+")`
  to show a command only when an editor document is active, avoiding unnecessary
  worker process startup.
- Override `ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)`.
  Guard parameters with `Requires.NotNull(...)` and keep work strictly async
  (no `.Result`/`.Wait()` or `async void`).

## Remote Editor Snapshots & Edits

Because the extension runs out-of-process, you never hold direct references to
in-proc WPF `ITextBuffer` instances. All reads and writes cross IPC via
immutable snapshots and batched edits:

1. Obtain the active text view:
   `using var textView = await context.GetActiveTextViewAsync(cancellationToken);`
2. Check `if (textView is null)` and return cleanly (editors can close between
   command click and RPC delivery).
3. Read text from `textView.Document.Text` (an immutable snapshot slice; use
   `CopyToString()` or range queries instead of assuming mutable buffer access).
4. Apply changes atomically through `Extensibility.Editor().EditAsync`:

```csharp
await Extensibility.Editor().EditAsync(
    batch =>
    {
        var editable = textView.Document.AsEditable(batch);
        editable.Replace(textView.Selection.Extent, replacement);
    },
    cancellationToken);
```

Always wrap `textView` in `using var` so remote snapshot handles release
immediately after the command completes. Batch multiple edits into one
`EditAsync` call so Visual Studio groups them as a single atomic undo unit and
minimizes IPC round-trips.

## Remote UI (`RemoteUserControl`)

Tool windows and dialogs in out-of-proc extensions use `RemoteUserControl`,
which renders XAML inside `devenv.exe` while binding data contexts over IPC:

- Keep data-context classes serializable with `[DataContract]` / `[DataMember]`
  (or toolkit observable data-context helpers provided by the SDK).
- Avoid direct WPF code-behind manipulating `VisualTree` elements; drive all
  state, commands, and validation through bound properties and async commands.
- Use `IDisposable` cleanup when closing remote tool window controls so event
  handlers and subscriptions release promptly.

## Diagnostics, Logging, and Hybrid Opt-In

- Inject `TraceSource` into commands/services to write structured diagnostics to
  Visual Studio's extension logs without blocking stdout.
- Use `Extensibility.Shell().ShowPromptAsync(...)` for simple user confirmations
  and `Extensibility.Documents()` / `Extensibility.Workspaces()` for file and
  workspace queries.
- Only opt into **Hybrid hosting** (`RequiresInProcessHosting = true` paired
  with `[ProvideBrokeredServiceHubService]`) when a required Visual Studio API
  does not exist out-of-proc. Isolate the legacy call behind a thin brokered
  interface and keep business logic out-of-proc where testable.
