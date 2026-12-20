# 08. Blazor Anti-Patterns: `Starship1` & `CallMovieWebApiAuto`

## Contents

- [1. `Starship1.razor`: `Model!.Id` Null-Forgiving Shortcut](#1-starship1razor-modelid-null-forgiving-shortcut-p16)
- [2. `CallMovieWebApiAuto.razor`: Discarded `await GetMovies` & `.Single` Crash](#2-callmoviewebapiautorazor-discarded-await-getmovies--single-crash-p17)
- [3. Summary Anti-Pattern Table](#3-summary-anti-pattern-table)
- [4. Verification Checklist](#4-verification-checklist)

Upstream provenance: `dotnet/blazor-samples` (`main @ ad093d7`, MIT code) `10.0/BlazorSample_BlazorWebApp/Components/Pages/Starship1.razor` (L4--L27), `10.0/BlazorWebAppCallWebApi/BlazorApp/BlazorApp.Client/Pages/CallMovieWebApiAuto.razor` (L88--L135);,.

## 1. `Starship1.razor`: `Model!.Id` Null-Forgiving Shortcut

In `Starship1.razor`, `Model` is declared nullable (`Model?`) and accessed via `Model!.Id`, masking nullability bugs and exposing mutable DTO properties directly to domain services.

```csharp
// [-] BAD: Nullable Model? with null-forgiving operator Model!.Id
// private Starship? Model { get; set; }
// Logger.LogInformation("Id = {Id}", Model!.Id);

// [+] GOOD: Eagerly initialized form model mapped to immutable sealed record on submit
private CreateShipFormModel Form { get; set; } = new();
// OnValidSubmit -> CreateShipCommand cmd = Form.ToCommand();
```

## 2. `CallMovieWebApiAuto.razor`: Discarded `await GetMovies` & `.Single` Crash

In `CallMovieWebApiAuto.razor` (L88--L135), `GetMovies` returns `Task<Movie[]?>`, yet `AddMovie`, `SaveMovie`, and `DeleteMovie` call `await GetMovies;` **discarding the returned array**, leaving the rendered UI permanently stale! Worse, `EditMovie(long id)` calls `Movies.Single(m => m.Id == id)`, throwing `InvalidOperationException` if a row was concurrently removed or missing.

```csharp
// [-] BAD: Discards return value + unguarded .Single() crash!
// await GetMovies();
// editMovie = movies.Single(m => m.Id == id);

// [+] GOOD: Assign returned immutable snapshot + safe lookup without .Single() exception
internal sealed record MovieItem(long Id, string Title);

internal sealed class MovieListState(Func<CancellationToken, Task<IReadOnlyList<MovieItem>>> fetchAsync)
{
    internal IReadOnlyList<MovieItem> Movies { get; private set; } = [];
    internal MovieItem? Selected { get; private set; }

    internal async Task RefreshAsync(CancellationToken ct) =>
        Movies = await fetchAsync(ct);

    internal bool TrySelect(long id)
    {
        MovieItem? match = Movies.FirstOrDefault(m => m.Id == id);
        if (match is null)
            return false;

        Selected = match;
        return true;
    }
}
```

## 3. Summary Anti-Pattern Table

| Anti-Pattern (`[-]`) | Failure Mode | Replacement (`[+]`) |
| --- | --- | --- |
| `Model!.Id` | Runtime `NullReferenceException` when form unbound | Eager `= new` form model -> immutable command |
| Discarded `await GetMovies;` | Stale UI after add/edit/delete | Assign result to state property (`Movies = await...`) |
| `Movies.Single(m => m.Id == id)` | Crashes UI circuit on missing/stale row | `FirstOrDefault` + `TrySelect` / user notice |
| Secrets in `[PersistentState]` | Exposed directly inside HTML payload | Persist only non-secret UI view state |
| `(MarkupString)userInput` | Stored/reflected XSS | Default Razor encoding or vetted allowlist sanitizer |

## 4. Verification Checklist

- `[+]` Zero `Model!.` or `null!` suppressions across `.razor` and `.razor.cs` files.
- `[+]` Every data-refresh method either returns `Task` mutating state or its return value is explicitly assigned (enable `CA2012` / code review).
- `[+]` Replace `.Single(...)` on dynamic UI collections with safe `FirstOrDefault` / `TryGet` handling.
- `[+]` Zero `MarkupString` casts on untrusted inputs and zero secrets inside `[PersistentState]`.
