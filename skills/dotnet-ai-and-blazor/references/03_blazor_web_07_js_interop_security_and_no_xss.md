# 07. JS Interop Security, `[JSInvokable]` & Preventing `MarkupString` XSS

## Contents

- [1. Treating `[JSInvokable]` Arguments as Untrusted Input](#1-treating-jsinvokable-arguments-as-untrusted-input)
- [2. Preventing XSS: Never Cast Untrusted Text to `MarkupString`](#2-preventing-xss-never-cast-untrusted-text-to-markupstring)
- [3. Safe `IJSRuntime` Patterns](#3-safe-ijsruntime-patterns)
- [4. Checklist](#4-checklist)

Upstream provenance:, ASP.NET Core Blazor security rules.

## 1. Treating `[JSInvokable]` Arguments as Untrusted Input

Any browser user with DevTools can invoke `[JSInvokable]` methods directly with arbitrary strings, oversized payloads, or invalid enum values. Validate **every** parameter just like a public HTTP API endpoint:

```csharp
using Microsoft.JSInterop;

internal sealed class PanelResizeCallback(Action<int> applyWidth)
{
    private const int MinWidth = 120;
    private const int MaxWidth = 2400;

    [JSInvokable("OnPanelResized")]
    public void OnPanelResized(int widthPx)
    {
        int clamped = Math.Clamp(widthPx, MinWidth, MaxWidth);
        applyWidth(clamped);
    }
}
```

## 2. Preventing XSS: Never Cast Untrusted Text to `MarkupString`

Razor automatically HTML-encodes `@value` output. Casting user-controlled or LLM-generated strings to `(MarkupString)value` bypasses encoding completely and creates an immediate **Cross-Site Scripting (XSS)** vulnerability!

```csharp
// [-] BAD: Direct MarkupString cast on user/API/LLM text (XSS!)
// MarkupString html = new(commentText);

// [+] GOOD: Render plain text via Razor automatic encoding `@commentText`.
// Only if rich HTML is genuinely required, sanitize server-side with a vetted allowlist
// sanitizer (e.g., Ganss.Xss HtmlSanitizer) before converting to MarkupString.
```

## 3. Safe `IJSRuntime` Patterns

- Never invoke `eval`, `new Function`, or construct inline JS strings via interpolation (`$"alert('{userInput}')"`); always pass structured arguments separately to imported ES modules (`./js/app.js`).
- Do **not** call `IJSRuntime` inside `OnInitialized` / `OnInitializedAsync` during server prerendering (JS runtime does not exist yet -- use `OnAfterRenderAsync(bool firstRender)`!).
- Pass `CancellationToken` to JS invocations on hot paths and keep JS payloads bounded.

## 4. Checklist

- `[+]` Validate and clamp all `[JSInvokable]` inputs on the .NET side.
- `[+]` Keep Razor's default HTML encoding; ban raw `(MarkupString)` on user/API/LLM strings.
- `[+]` Import scoped ES modules instead of calling `eval` or string-interpolated JS.
- `[+]` Guard JS calls inside `OnAfterRenderAsync(firstRender)` (never during prerender).
