# Blazor Web App: Render Modes, State Persistence, Forms & JS Interop (<= .NET 10)

- **Domain**: `dotnet-ai-and-blazor-web`
- **Target Scope**: `.NET 8`, `.NET 9`, and `.NET 10` (C# `12`, `13`, `14`; post-.NET 10 sample folders explicitly excluded)
- **Side**: Server & Client (ASP.NET Core Blazor Web App, SignalR circuits, and Blazor WebAssembly `.Client`)
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-015/05`: INV-015 Slice 5 (`dotnet/blazor-samples @ ad093d7`, `10.0/` sparse clone; official `learn.microsoft.com` Blazor Web App documentation)
- **License Hygiene**: `dotnet/blazor-samples` carries `CC-BY-4.0` (`LICENSE.md`) and `MIT` (`LICENSE-CODE.md`). All C# and Razor snippets below are minimal, original, license-clean `.NET 8--10` illustrations.

---

## 1. Context & When to Apply

Apply this guidance when building or reviewing ASP.NET Core **Blazor Web Apps** targeting `.NET 8`, `.NET 9`, or `.NET 10` across Static SSR, Streaming Rendering, Interactive Server, Interactive WebAssembly, and Interactive Auto render modes.

Key boundaries and scope notes:

- **Framework cap**: Covers `.NET 8` / `.NET 9` / `.NET 10` only. In `.NET 10`, declarative `[PersistentState]` reduces manual `PersistentComponentState` boilerplate; `.NET 8` and `.NET 9` apps continue to use `PersistentComponentState` explicitly.
- **C# hygiene exceptions in Razor**: Blazor `[Parameter]`, `[SupplyParameterFromForm]`, and `<EditForm>` bind targets require mutable properties on component classes or form view-models, and routed Razor components are generated as `public` partial classes. Keep **domain DTOs, commands, and persisted snapshots** as immutable `sealed record` types, and keep **non-component helper services, validators, and mappers** `internal sealed` by default.
- **Trust boundary**: Everything serialized into `[PersistentState]` / `PersistentComponentState` is embedded in the rendered HTML response, and every `.dll` / `.wasm` asset shipped to Interactive WebAssembly or Auto clients is fully inspectable by end users.
- **Evidence limits**: Static-only analysis of `dotnet/blazor-samples @ ad093d7` (`net10.0` sparse clone). Official `dotnet/blazor-samples` files intentionally simplify error handling and DTO immutability for pedagogical brevity; sample shortcuts are flagged honestly as `[ ]` or `[-]` items rather than silently copied.

### `.NET 8 / 9 / 10` Render Mode Selection Matrix

| Render Mode | Execution Host | Initial Load & SEO | State Persistence Boundary | Secret & Asset Boundary | Default Fit |
| --- | --- | --- | --- | --- | --- |
| **Static SSR** | Server (per HTTP request) | `[+]` Fastest / zero SignalR circuit | HTTP request / form POST / URL | Secrets stay on server | **Default** for content, marketing, and form-POST pages |
| **Streaming Rendering** | Server (chunked HTTP) | `[+]` Fast shell + progressive fill | HTTP request | Never stream secrets pre-auth | Slow DB/API reads without client interactivity |
| **Interactive Server** | Server (SignalR circuit) | `[+]` Fast prerender -> circuit | `[PersistentState]` / `PersistentComponentState` across prerender + reconnect | Secrets stay on server; RAM scales per circuit | Bounded-concurrency internal/LOB apps (`CP-01`) |
| **Interactive WebAssembly** | Browser (.NET WASM) | `[ ]` Larger initial download | Persisted state bridges prerender -> WASM | Zero secrets; all HTML/WASM state is client-visible | Client compute / offline-capable SPAs (`CP-02`) |
| **Interactive Auto** | Server circuit -> WASM on repeat visits | `[+]` Fast first load + later offload | Persisted state bridges 3 phases | Dual-host DI parity; zero secrets in `.Client` | Repeat-visit public apps with shared contracts (`CP-03`) |

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

**Summary**: `13` justified decisions (`6` `[+]` Best Practices, `3` `[ ]` Conditional Patterns, `4` `[-]` Anti-Patterns).

| ID | Decision | Status | Primary Pillars | Evidence (`INV-015/05`) |
| --- | --- | --- | --- | --- |
| `BP-01` | Canonical `.NET 10` Blazor Web App middleware pipeline (`createScopeForErrors`, `UseAntiforgery`, `MapStaticAssets`) | `[+]` | Security, Correctness, Performance | `P13` (`Program.cs` L9-L42) |
| `BP-02` | Default to Static SSR / Streaming Rendering and apply interactivity per component | `[+]` | Performance, Security, Maintainability | Section 3.3 render mode matrix |
| `BP-03` | Persist minimal non-secret view state via `[PersistentState]` (`.NET 10`) or `PersistentComponentState` (`.NET 8/9`) | `[+]` | Correctness, Performance, Security | `P14` (`PrerenderedCounter2.razor` L13-L29) |
| `BP-04` | Protect `<EditForm>` with `FormName`, antiforgery, `OnValidSubmit`, and immutable domain commands | `[+]` | Security, Correctness, Maintainability | `P16` (`Starship1.razor` L4-L27, hardened) |
| `BP-05` | Dispose `IJSObjectReference` / `DotNetObjectReference<T>` via `IAsyncDisposable` catching `JSDisconnectedException` | `[+]` | Correctness, Operational, Performance | `P15` (`CallJs6.razor` L18-L48, `CallDotnet1.razor` L31-L47) |
| `BP-06` | Enforce JS interop and render-output trust boundaries (validate `[JSInvokable]` inputs, no raw HTML sinks) | `[+]` | Security, Correctness | Section 2, 3.3, `P15` |
| `CP-01` | Interactive Server (SignalR circuits) for bounded-concurrency LOB apps | `[ ]` | Performance, Operational, Security | Section 3.3 |
| `CP-02` | Interactive WebAssembly for client-offloaded or offline-capable SPAs | `[ ]` | Security, Performance, Maintainability | Section 3.3 |
| `CP-03` | Interactive Auto for repeat-visit public apps with dual-host DI parity | `[ ]` | Maintainability, Correctness, Performance | Section 3.3, `P17` |
| `AP-01` | Null-forgiving `Model!.Id`, nullable form bind model, and unvalidated `OnSubmit` in `<EditForm>` | `[-]` | Correctness, Security, Maintainability | `P16` (`Starship1.razor` L4-L27) |
| `AP-02` | Discarded `await GetMovies()` return values, unguarded `.Single(...)`, and in-place row mutation | `[-]` | Correctness, Maintainability | `P17` (`CallMovieWebApiAuto.razor` L23, L88-L135) |
| `AP-03` | Persisting secrets, tokens, or PII in `[PersistentState]` / `PersistentComponentState` or WASM bundles | `[-]` | Security | Section 3.3, `P14` |
| `AP-04` | Unsanitized `MarkupString` XSS sinks and undisposed JS interop handles | `[-]` | Security, Correctness, Operational | `P15` contrast + OWASP XSS baseline |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+]` `BP-01`: Canonical `.NET 10` Blazor Web App Middleware Pipeline

- **Why Best Practice (5-Pillar)**:
  1. *Correctness*: Re-executing error and status-code pages with `createScopeForErrors: true` / `createScopeForStatusCodePages: true` guarantees isolated DI scopes rather than reusing a faulted request scope.
  2. *Security*: `UseHsts()`, `UseHttpsRedirection()`, and `UseAntiforgery()` sit in the exact order before endpoint execution, protecting enhanced form posts and SSR forms from CSRF and downgrade attacks.
  3. *Performance*: `MapStaticAssets()` (`.NET 9/10`, replacing `UseStaticFiles()` for framework/build-time assets) serves fingerprinted, pre-compressed static files with immutable cache headers and minimal runtime CPU.
  4. *Maintainability & AOT*: Follows the official ASP.NET Core template contract cleanly with zero custom reflection middleware.
  5. *Operational & Licensing*: MIT-licensed first-party hosting APIs with predictable production diagnostics.
- **Why Not Alternatives**: Placing `UseAntiforgery()` after `MapRazorComponents<App>()` breaks antiforgery enforcement; omitting `createScopeForErrors: true` risks leaking broken scoped services into `/Error`.

```csharp
// Original minimal .NET 10 Blazor Web App pipeline
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
```

### `[+]` `BP-02`: Default to Static SSR / Streaming Rendering; Escalate Per Component

- **Why Best Practice (5-Pillar)**:
  1. *Correctness*: Request-scoped Static SSR eliminates circuit-drop race conditions and stale SignalR state on pages that only render data or accept standard form submissions.
  2. *Security*: Zero client-side `.wasm` download and zero long-lived WebSocket state surface for public read-only pages.
  3. *Performance*: Minimizes server RAM (no idle SignalR circuits) and client startup latency; `[StreamRendering]` streams progressive HTML chunks without holding a WebSocket open.
  4. *Maintainability & AOT*: Keeps interactive islands small, explicit, and testable, avoiding global interactivity where it is not needed.
  5. *Operational & Licensing*: Lower cloud compute and bandwidth cost compared to app-wide Interactive Server or WASM.
- **Why Not Alternatives**: Enabling global `@rendermode InteractiveServer` on `App.razor` allocates a SignalR circuit for every crawler and anonymous reader; enabling global `InteractiveWebAssembly` ships the entire .NET runtime to pages that only display text.

```razor
@page "/catalog"
@attribute [StreamRendering]
@inject ICatalogReader CatalogReader

<PageTitle>Catalog</PageTitle>

@if (items is null)
{
    <p role="status">Loading catalog...</p>
}
else
{
    <ul>
        @foreach (var item in items)
        {
            <li>@item.Title</li>
        }
    </ul>
}

@code {
    private IReadOnlyList<CatalogItemDto>? items;

    protected override async Task OnInitializedAsync()
    {
        items = await CatalogReader.GetSummaryAsync();
    }
}
```

### `[+]` `BP-03`: Persist Minimal Non-Secret View State Across Prerender and Reconnect

- **Why Best Practice (5-Pillar)**:
  1. *Correctness*: Eliminates double-fetching and UI flicker between SSR prerendering and interactive activation (or Interactive Server reconnect in `.NET 10`).
  2. *Security*: Constraining persistence strictly to non-secret immutable view DTOs prevents leaking credentials, internal IDs, or PII into the HTML payload.
  3. *Performance*: Prevents redundant database/API calls during page hydration; keep payloads small and zero-extra-copy where feasible (for example, `ImmutableArray<T>` or compact `sealed record` snapshots).
  4. *Maintainability & AOT*: In `.NET 10`, declarative `[PersistentState]` replaces verbose `RegisterOnPersisting` / `TryTakeFromJson` boilerplate; `.NET 8/9` apps should still use `PersistentComponentState` cleanly with `IDisposable` subscription cleanup.
  5. *Operational & Licensing*: Built-in framework feature with predictable JSON serialization; tune `AllowUpdates` and `RestoreBehavior` explicitly when stale reconnect data would mislead users.
- **Why Not Alternatives**: Disabling prerendering (`prerender: false`) works around double-loading at the cost of blank first paint and degraded SEO. Calling `OnInitializedAsync` without persistence doubles backend load on every navigation.

```razor
@page "/dashboard-summary"
@rendermode InteractiveServer
@inject IMetricsReader MetricsReader

<p role="status">Active jobs: @(Summary?.ActiveJobs ?? 0)</p>

@code {
    // .NET 10 declarative persistence; use immutable sealed record payload.
    // Never store secrets, tokens, or PII here (serialized into HTML).
    [PersistentState]
    public DashboardSummary? Summary { get; set; }

    protected override async Task OnInitializedAsync()
    {
        Summary ??= await MetricsReader.GetNonSensitiveSummaryAsync();
    }

    public sealed record DashboardSummary(int ActiveJobs, DateTimeOffset CapturedAtUtc);
}
```

*(Note: For `.NET 8` / `.NET 9` targets, register `PersistentComponentState.RegisterOnPersisting(...)`, read via `TryTakeFromJson<DashboardSummary>(...)`, and dispose the `PersistingComponentStateSubscription` in `IDisposable.Dispose()`.)*

### `[+]` `BP-04`: Protect `<EditForm>` with `FormName`, Antiforgery, Validation & Immutable Commands

- **Why Best Practice (5-Pillar)**:
  1. *Correctness*: Non-null form view-model initialization eliminates null-forgiving operators (`Model!.`), and `OnValidSubmit` ensures invalid forms do not execute submit handlers.
  2. *Security*: Explicit `FormName` (for Static SSR) paired with `UseAntiforgery()` enforces CSRF protection. **Client-side validation is UX only**; handlers must re-validate invariants and authorization on the server.
  3. *Performance*: Static SSR enhanced form POST handles CRUD without holding an active SignalR circuit.
  4. *Maintainability & AOT*: Explicitly honors the Razor mutability exception on the private form bind model while mapping validated input into an immutable `sealed record` domain command processed by an `internal sealed` handler.
  5. *Operational & Licensing*: Produces structured validation feedback (`ValidationSummary` / `ValidationMessage`) and avoids silent partial-state updates.
- **Why Not Alternatives**: Using `OnSubmit` bypasses `<DataAnnotationsValidator />` automatically, letting invalid payloads reach submit handlers unless `EditContext.Validate()` is called manually. Binding directly to EF Core entities exposes over-posting vulnerabilities.

```razor
@page "/ships/register"
@using System.ComponentModel.DataAnnotations
@inject IShipRegistrationHandler Handler

<EditForm Model="Model" FormName="RegisterShip" OnValidSubmit="HandleValidSubmitAsync" Enhance>
    <DataAnnotationsValidator />
    <ValidationSummary />

    <label>
        Identifier:
        <InputText @bind-Value="Model.Identifier" />
    </label>
    <button type="submit">Register</button>
</EditForm>

@code {
    // Razor mutability exception: bind target needs mutable properties.
    [SupplyParameterFromForm(FormName = "RegisterShip")]
    private RegisterShipForm Model { get; set; } = new();

    private async Task HandleValidSubmitAsync()
    {
        var command = new RegisterShipCommand(Model.Identifier.Trim());
        await Handler.RegisterAsync(command, CancellationToken.None);
    }

    private sealed class RegisterShipForm
    {
        [Required, StringLength(32)]
        public string Identifier { get; set; } = string.Empty;
    }
}
```

```csharp
// Separate immutable domain command + internal sealed handler
public sealed record RegisterShipCommand(string Identifier);

internal interface IShipRegistrationHandler
{
    Task RegisterAsync(RegisterShipCommand command, CancellationToken cancellationToken);
}
```

### `[+]` `BP-05`: Deterministic `IAsyncDisposable` Cleanup Catching `JSDisconnectedException`

- **Why Best Practice (5-Pillar)**:
  1. *Correctness*: Importing ES modules inside `OnAfterRenderAsync(bool firstRender)` ensures JS interop never runs during server prerendering. In Blazor, `IAsyncDisposable.DisposeAsync()` takes precedence over `IDisposable.Dispose()`.
  2. *Security*: Promptly disposing `DotNetObjectReference<T>` removes JS-callable instance entry points when the component unmounts, shrinking the live attack surface.
  3. *Performance*: Releases browser module references and pinned managed objects immediately rather than waiting for circuit teardown (prevents circuit memory leaks).
  4. *Maintainability & AOT*: Follows the exact canonical `.NET 10` pattern from `CallJs6.razor` and `CallDotnet1.razor`, wrapping `DisposeAsync()` cleanly without swallowing unexpected exceptions (catch `JSDisconnectedException` only).
  5. *Operational & Licensing*: Eliminates false-positive `JSDisconnectedException` crash alerts when users close tabs or lose connectivity.
- **Why Not Alternatives**: Catching bare `Exception` masks real bugs during disposal; omitting `DisposeAsync()` leaks `IJSObjectReference` and `DotNetObjectReference<T>` handles for the entire circuit lifetime.

```razor
@implements IAsyncDisposable
@inject IJSRuntime JS

@code {
    private IJSObjectReference? module;
    private DotNetObjectReference<ClipboardInterop>? selfRef;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        module = await JS.InvokeAsync<IJSObjectReference>("import", "./Components/ClipboardInterop.razor.js");
        selfRef = DotNetObjectReference.Create(this);
        await module.InvokeVoidAsync("attach", selfRef);
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        selfRef?.Dispose();
        selfRef = null;

        if (module is not null)
        {
            try
            {
                await module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                // Circuit already disconnected; browser resources are gone.
            }
            finally
            {
                module = null;
            }
        }
    }
}
```

### `[+]` `BP-06`: Strict JS Interop and Render-Output Trust Boundaries

- **Why Best Practice (5-Pillar)**:
  1. *Correctness*: Validates argument shape, length, and state before crossing from untrusted JS into server or WASM C# logic.
  2. *Security*: Razor's default HTML encoding blocks XSS; treating `[JSInvokable]` parameters identically to external HTTP inputs prevents forged payloads, authorization bypass, and injection.
  3. *Performance*: Bounds payload sizes transferred over the SignalR JS-interop bridge (default server message size limit protects circuits from oversized frame DoS).
  4. *Maintainability & AOT*: Keeps interop contracts narrow and explicit, avoiding dynamic JSON bags or ad-hoc `eval`-style JS wrappers.
  5. *Operational & Licensing*: Pairs cleanly with strict Content Security Policy (CSP) headers without requiring `unsafe-eval`.
- **Why Not Alternatives**: Passing raw HTML strings into `MarkupString` or invoking `eval` via `IJSRuntime` breaks CSP and enables XSS if any upstream field contains attacker-controlled text.

```csharp
internal sealed class InteropInputValidator
{
    internal static bool TryNormalizeCode(string? raw, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(raw) || raw.Length > 32)
        {
            return false;
        }

        foreach (var ch in raw)
        {
            if (!char.IsAsciiLetterOrDigit(ch) && ch != '-')
            {
                return false;
            }
        }

        normalized = raw.ToUpperInvariant();
        return true;
    }
}
```

---

### `[ ]` `CP-01`: Interactive Server (SignalR Circuits)

- **Apply Only When**:
  - Building internal, enterprise, or line-of-business tools with bounded concurrent active users and reliable network latency.
  - Sensitive logic, database connections, or API credentials must never leave the server.
- **Do NOT Apply When**:
  - Serving high-volume anonymous public traffic with spiky concurrency, or supporting offline/disconnected operation.
- **Why Conditional (5-Pillar Trade-Off)**: Keeps secrets safely on the server and initial download tiny (`[+]` Security & load speed), but trades server RAM and sticky-session / SignalR backplane complexity for every connected circuit (`[-]` horizontal scale cost). Configure bounded `DisconnectedCircuitMaxRetained`, `DisconnectedCircuitRetentionPeriod`, and explicit per-circuit timeouts.

### `[ ]` `CP-02`: Interactive WebAssembly

- **Apply Only When**:
  - Offloading UI compute to the browser, minimizing per-user server RAM, or supporting offline-capable PWA workflows matters.
  - Users can tolerate the initial `.wasm` runtime download cost.
- **Do NOT Apply When**:
  - Pages need instant SEO first load without prerendering, or developers are tempted to store API keys, signing secrets, or authoritative authZ checks in `.Client`.
- **Why Conditional (5-Pillar Trade-Off)**: Scales horizontally like static assets (`[+]` server cost & latency after warm load), but every byte in the `.Client` assembly and persisted prerender state is publicly inspectable (`[-]` security boundary discipline required). Always pair with a backend HTTP/BFF API enforcing authentication, authorization, and rate limiting.

### `[ ]` `CP-03`: Interactive Auto (Server Circuit -> WASM)

- **Apply Only When**:
  - Public or hybrid apps have high repeat-visit ratios where fast initial load (Server circuit) and repeat-visit offload (WASM) justify dual-runtime maintenance.
  - Every component-injected service interface has clean, parity-tested implementations in **both** the server host and the `.Client` project (typically calling server APIs from `.Client` via typed `IHttpClientFactory` clients).
- **Do NOT Apply When**:
  - The team does not want to maintain, test, and authorize two execution paths for every interactive page, or the page requires server-only APIs directly inside the component.
- **Why Conditional (5-Pillar Trade-Off)**: Combines the best load/offload characteristics (`[+]` UX), but doubles DI registration, serialization, and testing surface across Server -> Prerender -> WASM phases (`[-]` operational & maintenance cost). Always bridge all three phases with `[PersistentState]` / `PersistentComponentState` and verify immutable state updates (`AP-02`).

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-]` `AP-01`: Null-Forgiving `Model!.Id`, Nullable Form Bind Model & Unvalidated `OnSubmit`

- **What It Looks Like**: Declaring `[SupplyParameterFromForm] private Starship? Model { get; set; }`, binding `<InputText @bind-Value="Model!.Id" />` with a null-forgiving operator, using a mutable `public class` directly as both form model and domain payload, and wiring `OnSubmit` without validation (`<DataAnnotationsValidator />` + `OnValidSubmit`).
- **Why It Is a Bad Practice**: Concrete counter-evidence in `INV-015/05` `P16` (`dotnet/blazor-samples @ ad093d7`, `10.0/BlazorSample_BlazorWebApp/Components/Pages/Starship1.razor` L4-L27). Line 8 suppresses nullable flow analysis with the null-forgiving operator on `Model`; line 4 uses `OnSubmit`, which skips built-in validation; line 24 exposes a mutable `public class Starship` instead of separating a private form bind model from an immutable `sealed record` domain command.
- **Replace With**: Initialize `private RegisterShipForm Model { get; set; } = new();`, use `OnValidSubmit` with `<DataAnnotationsValidator />`, add explicit `FormName`, map validated fields into an immutable `sealed record` command, and re-validate on the server (`BP-04`).

### `[-]` `AP-02`: Discarded Refresh Calls, Unguarded `.Single(...)` & In-Place Row Mutation

- **What It Looks Like**: Helper method `GetMovies()` returns `Task<Movie[]?>` rather than mutating component state, while `@bind:after="GetMovies"` and `AddMovie` / `SaveMovie` / `DeleteMovie` call `await GetMovies();` without assigning the result to `Movies`. Meanwhile, `EditMovie(long id)` calls `Movies.Single(i => i.Id == id)` without guarding missing/duplicate IDs and assigns the array element reference straight to `editMovie`.
- **Why It Is a Bad Practice**: Concrete counter-evidence in `INV-015/05` `P17` (`dotnet/blazor-samples @ ad093d7`, `10.0/BlazorWebAppCallWebApi/BlazorApp/BlazorApp.Client/Pages/CallMovieWebApiAuto.razor` L23, L88-L135):
  - **4 silent stale-UI bugs**: L23 (`@bind:after="GetMovies"`), L116 (`AddMovie`), L127 (`SaveMovie`), and L134 (`DeleteMovie`) all discard the returned array, leaving `Movies` stale after every filter toggle or CRUD operation.
  - **Unhandled crash**: L104 `Movies.Single(i => i.Id == id)` throws `InvalidOperationException` if a row disappears concurrently or duplicates appear.
  - **Cancel/rollback bug**: Because `editMovie` aliases the object inside `Movies`, editing inputs mutates the rendered table row in-place even before the user clicks Save or after clicking Cancel.
- **Replace With**: Assign refreshed `ImmutableArray<MovieDto>` snapshots explicitly inside `RefreshAsync()`, look up rows defensively with `FirstOrDefault`, copy fields into a dedicated mutable edit draft model (leaving the displayed list untouched until Save succeeds), and pass `CancellationToken` to API calls.

```csharp
// Original hardened replacement for CallMovieWebApiAuto state mutations
public sealed record MovieDto(long Id, string Name, bool IsWatched);

private sealed class MovieEditDraft
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsWatched { get; set; }
}

private ImmutableArray<MovieDto> movies = [];
private MovieEditDraft? editDraft;
private string? statusMessage;

private async Task RefreshMoviesAsync(CancellationToken cancellationToken)
{
    IReadOnlyList<MovieDto> loaded = await MovieService.GetMoviesAsync(getWatchedMovies, cancellationToken);
    movies = [.. loaded];
}

private void BeginEdit(long id)
{
    MovieDto? match = movies.FirstOrDefault(m => m.Id == id);
    if (match is null)
    {
        statusMessage = "Selected item is no longer available.";
        editDraft = null;
        return;
    }

    // Copy into isolated draft so Cancel never mutates the rendered row.
    editDraft = new MovieEditDraft
    {
        Id = match.Id,
        Name = match.Name,
        IsWatched = match.IsWatched
    };
}
```

### `[-]` `AP-03`: Leaking Secrets, Tokens, or PII into `[PersistentState]` or WASM Bundles

- **What It Looks Like**: Annotating a user profile, API key, raw access token, or internal pricing object with `[PersistentState]` (or serializing it via `PersistentComponentState`), or bundling client secrets into a `.Client` WebAssembly project's `appsettings.json`.
- **Why It Is a Bad Practice**: Per `INV-015/05` Section 3.3 and `P14`, Blazor embeds persisted prerender state directly into the HTML response sent to the browser, and browsers download every WASM `.dll` and `wwwroot/appsettings.json` in cleartext. Any user (or intermediary caching/logging HTML) can inspect and extract those values.
- **Replace With**: Persist strictly minimal, non-secret UI view state (`BP-03`). Keep bearer tokens and API keys strictly on the server (for example, cookie-authenticated BFF forwarding requests to downstream APIs) and never embed secrets inside `.Client` projects.

### `[-]` `AP-04`: Unsanitized `MarkupString` XSS Sinks & Undisposed JS Interop Handles

- **What It Looks Like**: Casting user-supplied, database-stored, or LLM-generated HTML strings directly to `(MarkupString)userHtml`, or calling `JS.InvokeAsync<IJSObjectReference>("import", ...)` / `DotNetObjectReference.Create(this)` without implementing `IAsyncDisposable` and catching `JSDisconnectedException`.
- **Why It Is a Bad Practice**:
  - `(MarkupString)` bypasses Razor's automatic HTML encoding; any unescaped `<script>` or event-handler attribute executes in the user's browser session (XSS, OWASP A03).
  - Omitting `IAsyncDisposable` leaks `IJSObjectReference` and `DotNetObjectReference<T>` references per circuit (memory exhaustion / DoS under long-lived Interactive Server sessions; contrast `INV-015/05` `P15` `CallJs6.razor` L36-L48).
  - Failing to catch `JSDisconnectedException` floods logs with noise whenever a client closes a browser tab or drops Wi-Fi.
- **Replace With**: Render untrusted text with standard Razor `@value` encoding (or run a strict server-side HTML allowlist sanitizer before ever creating `MarkupString`), and dispose all JS interop handles deterministically inside `IAsyncDisposable.DisposeAsync()` catching only `JSDisconnectedException` (`BP-05`, `BP-06`).

---

## 5. Production Hardening & Review Checklist

- [ ] **Pipeline Order (`.NET 10`)**: Confirm `UseExceptionHandler("/Error", createScopeForErrors: true)`, `UseHsts()`, `UseStatusCodePagesWithReExecute(..., createScopeForStatusCodePages: true)`, `UseHttpsRedirection()`, `UseAntiforgery()`, `MapStaticAssets()`, and `MapRazorComponents<App>()` appear in canonical order (`BP-01`).
- [ ] **Minimal Interactivity**: Verify pages default to Static SSR or `[StreamRendering]` and opt into Interactive Server / WASM / Auto strictly where client interactivity is justified (`BP-02`, `CP-01`--`CP-03`).
- [ ] **Persisted State Hygiene**: Confirm every `[PersistentState]` / `PersistentComponentState` payload is small, immutable (`sealed record` / `ImmutableArray<T>`), and contains **zero** secrets, tokens, or unnecessary PII (`BP-03`, `AP-03`).
- [ ] **WASM / Auto Boundary**: Verify `.Client` projects contain zero secrets, zero direct DB drivers, and clean DI parity with the server host (`CP-02`, `CP-03`, `AP-03`).
- [ ] **Form Security & Hygiene**: Confirm `<EditForm>` declares `FormName`, uses `OnValidSubmit` + `<DataAnnotationsValidator />`, binds to a non-null private form model (zero null-forgiving `!.` shortcuts), maps to an immutable `sealed record` command, and re-validates + authorizes on the server (`BP-04`, `AP-01`).
- [ ] **State Refresh & Lookup Safety**: Confirm async loader methods assign their return values explicitly (no discarded `Task<T>` results), avoid unguarded `.Single(...)`, and edit isolated draft objects rather than mutating displayed collection items in-place (`AP-02`).
- [ ] **JS Interop Lifecycle**: Confirm ES module imports run in `OnAfterRenderAsync(firstRender)`, every `IJSObjectReference` and `DotNetObjectReference<T>` is disposed in `IAsyncDisposable.DisposeAsync()`, and only `JSDisconnectedException` is swallowed during teardown (`BP-05`, `AP-04`).
- [ ] **XSS & Interop Trust Boundary**: Confirm zero unsanitized `MarkupString` sinks, all `[JSInvokable]` inputs are validated and authorized, and CSP headers avoid `unsafe-eval` (`BP-06`, `AP-04`).
- [ ] **C# Hygiene Exceptions Documented**: Confirm domain DTOs/commands are immutable `sealed record`s and helper services/validators are `internal sealed`, reserving mutability and `public` visibility strictly for Razor component classes, `[Parameter]`, and `[SupplyParameterFromForm]` bind models.
- [ ] **Framework Cap**: Confirm target frameworks are strictly `net8.0`, `net9.0`, or `net10.0` (zero post-.NET 10 preview targets).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 5-Pillar Justification Rubric, license hygiene, and `.NET <= 10` cap.
- `INV-015` (`README.md`) -- `INV-015` investigation index.
- `INV-015/05` (`05-dotnet-ai-mcp-sdk-and-blazor-web.md`) -- Primary static analysis (`P13`--`P17`, render mode selector matrix, hygiene defects).
- Upstream provenance: `dotnet/blazor-samples @ ad093d7`, `CC-BY-4.0` / `MIT`, sparse `9.0/` + `10.0/`
- Upstream files inspected statically (`dotnet/blazor-samples @ ad093d7`):
  - `10.0/BlazorSample_BlazorWebApp/Program.cs` (L9-L42) -- `BP-01`
  - `10.0/BlazorSample_BlazorWebApp/Components/Pages/PrerenderedCounter2.razor` (L13-L29) -- `BP-03`
  - `10.0/BlazorSample_BlazorWebApp/Components/Pages/CallJs6.razor` (L18-L48) -- `BP-05`, `AP-04`
  - `10.0/BlazorSample_BlazorWebApp/Components/Pages/CallDotnet1.razor` (L31-L47) -- `BP-05`, `BP-06`
  - `10.0/BlazorSample_BlazorWebApp/Components/Pages/Starship1.razor` (L4-L27) -- `BP-04`, `AP-01`
  - `10.0/BlazorWebAppCallWebApi/BlazorApp/BlazorApp.Client/Pages/CallMovieWebApiAuto.razor` (L23, L88-L135) -- `AP-02`
- Official `.NET 8 / 9 / 10` documentation: `https://learn.microsoft.com/aspnet/core/blazor/` (render modes, `[PersistentState]`, forms/antiforgery, `IAsyncDisposable`, `JSDisconnectedException`, `MapStaticAssets`).
