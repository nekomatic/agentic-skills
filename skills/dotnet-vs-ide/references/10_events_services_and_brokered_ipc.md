# Events, Service Lifetime, and Brokered Service IPC

Long-lived Visual Studio sessions stay open for hours or days. Leaked event
handlers, unguarded service lookups, and undisposed brokered IPC proxies
gradually accumulate memory and stale COM callbacks inside `devenv.exe`.

## Subscribing and Unsubscribing `VS.Events`

`Community.VisualStudio.Toolkit` exposes typed events under `VS.Events`
(`DocumentEvents`, `SolutionEvents`, `BuildEvents`, `ProjectItemsEvents`,
`WindowEvents`, `ShellEvents`).

- Hook events only when your feature actually needs them; avoid subscribing in
  an eagerly auto-loaded package when a tool window or command suffices.
- Keep handlers fast and synchronous (`void`) -- dispatch async work through
  `JoinableTaskFactory.RunAsync(...).FileAndForget("Ext/Event/Name")` (never
  `async void`, `VSTHRD100`).
- Always null-check event arguments (`Project?`, `DocumentView.Document?.FilePath`)
  because events fire during partial load and teardown.
- Unsubscribe every handler inside `Package.Dispose(bool disposing)` or your
  control/service `Dispose()` method.

```csharp
internal sealed class SolutionObserver : IDisposable
{
    private readonly JoinableTaskFactory _jtf;
    private readonly CancellationToken _ct;

    public SolutionObserver(JoinableTaskFactory jtf, CancellationToken ct)
    {
        _jtf = jtf;
        _ct = ct;
        VS.Events.SolutionEvents.OnAfterOpenProject += OnAfterOpenProject;
    }

    private void OnAfterOpenProject(Project? project)
    {
        if (project is null)
        {
            return;
        }

        _jtf.RunAsync(() => VS.StatusBar.ShowMessageAsync($"Opened {project.Name}"))
            .FileAndForget("MyExt/Solution/AfterOpenProject");
    }

    public void Dispose()
    {
        VS.Events.SolutionEvents.OnAfterOpenProject -= OnAfterOpenProject;
    }
}
```

## Proffering Brokered Services (Out-of-Proc & Hybrid)

Brokered services expose versioned async RPC contracts across process
boundaries between `devenv.exe` and out-of-proc workers:

- Define a narrow, immutable async interface (`I*Service`) returning `Task<T>`
  and accepting `CancellationToken` as its final parameter.
- In out-of-proc `VisualStudio.Extensibility`, register the service with
  `Extension.InitializeServices` and expose it via `ProfferBrokeredService(...)`.
- In hybrid extensions (`RequiresInProcessHosting = true`), annotate the
  in-proc package with `[ProvideBrokeredServiceHubService]` and keep the shim
  strictly limited to legacy `IVs*`/COM calls.
- Use immutable `sealed record` / `[DataContract]` DTOs across IPC; never pass
  live COM objects, `EnvDTE` references, or WPF controls over RPC.

## Consuming `IServiceBroker` Proxies Safely

Acquiring a brokered service allocates an IPC proxy that **must** be disposed
deterministically once finished:

```csharp
var proxy = await serviceBroker.GetProxyAsync<IMyRemoteService>(
    MyServiceDescriptors.RemoteService,
    cancellationToken);
if (proxy is null)
{
    return;
}

try
{
    await proxy.RunOperationAsync(request, cancellationToken);
}
finally
{
    (proxy as IDisposable)?.Dispose();
}
```

Never cache a short-lived brokered proxy across solution closes without
handling `AuthorizationService` / disconnection faults (`ConnectionLostException`).
Always dispose proxies inside `finally` blocks (or `using` when the proxy
interface inherits `IDisposable`).

## Disposal Checklist

- [ ] Every `+=` on `VS.Events` or editor events has a matching `-=` in `Dispose()` / `Closed`.
- [ ] All `GetServiceAsync` and `GetProxyAsync` results are null-checked.
- [ ] Every brokered proxy is disposed inside `finally` or `using`.
- [ ] Event handlers route async work through `JTF.RunAsync(...).FileAndForget(...)`.
- [ ] IPC DTOs are immutable and contain zero UI/COM references.
