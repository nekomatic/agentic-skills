# 05. `<EditForm>`, `FormName`, Antiforgery & Immutable Commands

## Contents

- [1. Documented Blazor Form Mutability Exception](#1-documented-blazor-form-mutability-exception)
- [2. Safe `<EditForm>` Mapping to Immutable `sealed record`](#2-safe-editform-mapping-to-immutable-sealed-record)
- [3. Static SSR `FormName` & Antiforgery](#3-static-ssr-formname--antiforgery)
- [4. Checklist](#4-checklist)

Upstream provenance: `dotnet/blazor-samples` (`main @ ad093d7`, MIT code) `10.0/BlazorSample_BlazorWebApp/Components/Pages/Starship1.razor` (L4--L27);.

## 1. Documented Blazor Form Mutability Exception

Blazor's two-way `<InputText @bind-Value="...">`, `[SupplyParameterFromForm]`, and `[Parameter]` binding infrastructure requires **mutable properties on the local UI form model**. Keep that mutability strictly trapped inside a tiny private/internal form DTO and map it immediately into an **immutable `sealed record` command** upon valid submission.

## 2. Safe `<EditForm>` Mapping to Immutable `sealed record`

Initialize the form model eagerly (`new`) so you **never** need `Model!.Id`:

```csharp
using System.ComponentModel.DataAnnotations;

// Local mutable binding model (strictly scoped to EditForm!)
internal sealed class CreateShipFormModel
{
    [Required, StringLength(40)]
    public string CallSign { get; set; } = string.Empty;

    [Range(1, 10_000)]
    public int CrewCapacity { get; set; } = 1;

    internal CreateShipCommand ToCommand() =>
        new(CallSign.Trim(), CrewCapacity);
}

// Immutable domain command passed to application service
internal sealed record CreateShipCommand(string CallSign, int CrewCapacity);
```

```csharp
// Submitting handler passes immutable command (zero null! / zero mutable leak)
internal static async Task SubmitValidFormAsync(
    CreateShipFormModel form,
    Func<CreateShipCommand, CancellationToken, Task> createAsync,
    CancellationToken ct)
{
    CreateShipCommand command = form.ToCommand();
    await createAsync(command, ct);
}
```

## 3. Static SSR `FormName` & Antiforgery

On Static SSR `<EditForm>` pages:
- Always provide a unique **`FormName`** (`<EditForm Model="Model" FormName="create-ship" OnValidSubmit="HandleSubmitAsync">`).
- Never omit `<AntiforgeryToken />` or `app.UseAntiforgery` (Blazor renders the hidden antiforgery input automatically inside `<EditForm>` when `UseAntiforgery` is active).
- Re-validate every business invariant on the server handler (client/WASM validation is UX only, never a security boundary!).

## 4. Checklist

- `[+]` Eagerly initialize `Model { get; set; } = new;` (zero `Model!.Id` null-forgiving operators).
- `[+]` Convert mutable `EditForm` models to immutable `sealed record` commands immediately on valid submit.
- `[+]` Always specify `FormName` and enforce `UseAntiforgery` on SSR forms.
- `[+]` Enforce authorization and server-side validation inside the submit handler.
