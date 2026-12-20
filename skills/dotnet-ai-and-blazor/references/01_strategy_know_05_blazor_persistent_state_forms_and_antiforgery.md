# 05. `.NET 10` `[PersistentState]`, `EditForm` Antiforgery & Data Hygiene

## Contents

- [Declarative `[PersistentState]` (`.NET 10`)](#declarative-persistentstate-net-10)
- [`<EditForm>` Antiforgery & Mutability Boundary](#editform-antiforgery--mutability-boundary)
- [Case Study Fix: `CallMovieWebApiAuto.razor` Defects](#case-study-fix-callmoviewebapiautorazor-defects-p17)
- [Verification Checklist](#verification-checklist)

## Declarative `[PersistentState]` (`.NET 10`)

Attributed to `dotnet/blazor-samples @ ad093d7`
(`10.0/BlazorSample_BlazorWebApp/Components/Pages/PrerenderedCounter2.razor`
L13-L29):

- Replaces manual `PersistentComponentState` register/try-take boilerplate
 across prerender -> circuit -> WASM transitions and circuit reconnects.
- Optional controls: `AllowUpdates = true`, `RestoreBehavior = RestoreBehavior.SkipInitialValue`
 or `SkipLastSnapshot`.
- **Security invariant**: Persisted state is serialized into the initial HTML
 payload -- **NEVER** persist secrets, bearer tokens, internal SQL fields, or
 sensitive PII not intended for the client browser!

## `<EditForm>` Antiforgery & Mutability Boundary

Attributed to `10.0/BlazorSample_BlazorWebApp/Components/Pages/Starship1.razor`
(L4-L27):

- `<EditForm FormName="...">` automatically embeds and validates antiforgery
 tokens on Static SSR form POSTs (returning HTTP 400 on missing/invalid tokens).
- **Hygiene exception & contrast**: Blazor `[Parameter]`,
 `[SupplyParameterFromForm]`, and `@bind-Value` form bindings require mutable
 properties on the form view-model class. Keep **domain DTOs and API commands**
 as immutable `internal sealed record` types, never expose mutable entities
 directly to `<EditForm>`, and **never write `Model!.Id`** ( `[-]`):

```csharp
internal sealed record CreateOrderCommand(string CustomerName, int Quantity);

internal sealed class CreateOrderForm
{
    public string CustomerName { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;

    internal CreateOrderCommand ToCommand() => new(CustomerName.Trim(), Quantity);
}
```

Initialize form models non-null (`private CreateOrderForm Model { get; set; } = new;`)
and always re-validate permissions and business rules on the server handler.

## Case Study Fix: `CallMovieWebApiAuto.razor` Defects

Verified bug in `dotnet/blazor-samples @ ad093d7`
(`CallMovieWebApiAuto.razor` L88-L135):

- `GetMovies` returned `Task<Movie[]?>`, yet `AddMovie`, `SaveMovie`, and
 `DeleteMovie` called `await GetMovies;` **discarding the return value**
 (stale UI bug!).
- `EditMovie` called `Movies.Single(i => i.Id == id)` without handling missing
 IDs (throws `InvalidOperationException`!).
- **Fix**: Assign `Movies = await service.GetMoviesAsync(ct);` explicitly (or
 use `IReadOnlyList<MovieDto>`), and replace `.Single(...)` with
 `FirstOrDefault(...)` pattern matching returning explicit UI error state.

## Verification Checklist

- `[ ]` `[PersistentState]` holds only minimal, non-secret UI view state.
- `[ ]` Static SSR `<EditForm>` sets `FormName` and runs behind `UseAntiforgery`.
- `[ ]` Zero `Model!.Property` null-forgiving operators in Razor forms.
- `[ ]` Form binding models stay strictly separated from immutable `sealed record` commands/DTOs.
- `[ ]` Async reload calls assign their returned snapshot rather than discarding `Task<T>`.
