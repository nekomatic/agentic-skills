# 05 - Template Engines: Handlebars.Net, DotLiquid & Fluid Sandboxing

Template engines are specialized text parsers and evaluators. When templates are
authored by end users, tenants, or external CMS operators, **sandboxing,
reflection denial, file-system lockdown, and iteration caps** are mandatory.

## Contents

- [1. Security Comparison](#1-security-comparison)
- [2. Handlebars.Net (Isolated Environments & Escaping)](#2-handlebarsnet-isolated-environments--escaping)
- [3. DotLiquid (Sandboxed `Drop` & Iteration Caps)](#3-dotliquid-sandboxed-drop--iteration-caps)
- [4. Fluid (Modern Liquid Alternative)](#4-fluid-modern-liquid-alternative)
- [5. Universal Template Sandboxing Rules](#5-universal-template-sandboxing-rules)

## 1. Security Comparison

| Engine | Default Sandbox? | Reflection Exposure | File-System Includes | Native AOT Fit |
| --- | --- | --- | --- | --- |
| `Handlebars.Net` | `[-]` No | Reflects public properties/methods on model | Optional custom loader | `[ ]` Test trimming |
| `DotLiquid` | `[+]` Yes (allowlist) | Blocked unless `Drop` / `RegisterSafeType` | Requires `FileSystem` registration | `[ ]` Reflection naming |
| `Fluid` | `[+]` Yes (allowlist) | Blocked unless `MemberAccessStrategy.Register` | Disabled (`NullFileProvider`) by default | `[+]` `Parlot`-backed AST |

> Never use Razor (`@code` / C# compilation) for untrusted user-supplied
> templates -- Razor compiles arbitrary C# code inside your host process.

## 2. Handlebars.Net (Isolated Environments & Escaping)

- **Always use `Handlebars.Create()`** instead of the global static `Handlebars`
  instance when tenants, modules, or tests need distinct helpers/partials.
- **Compile once, render many times**: `handlebars.Compile(source)` parses and
  builds a reusable delegate. Validate template syntax at startup/upload time.
- **Escaping boundary**: Inside custom helpers, use `writer.Write(...)` for
  untrusted/user text (HTML-escaped automatically). Reserve
  `writer.WriteSafeString(...)` strictly for pre-escaped, trusted markup to
  prevent XSS.
- **Pass flattened immutable view-models** (not raw EF Core entities, services,
  or secrets) to eliminate deep `../../` paths and unintended property exposure.
- **Disable untrusted dynamic helper registration**: never expose reflection
  helpers or file-system partial loaders to user-authored templates.

```csharp
using HandlebarsDotNet;

internal sealed record WelcomeModel(string DisplayName, int UnreadCount);

internal sealed class IsolatedEmailRenderer
{
    private readonly IHandlebars _hbs;
    private readonly HandlebarsTemplate<object, string> _welcome;

    public IsolatedEmailRenderer()
    {
        var config = new HandlebarsConfiguration
        {
            NoEscape = false,
            FileSystem = null // No arbitrary disk access from partials
        };
        _hbs = Handlebars.Create(config);
        _hbs.RegisterHelper("upper", static (writer, _, args) =>
        {
            var text = args.Length > 0 ? args[0]?.ToString() ?? string.Empty : string.Empty;
            writer.Write(text.ToUpperInvariant()); // HTML-escaped via Write()
        });
        _welcome = _hbs.Compile("Hello {{upper DisplayName}} ({{UnreadCount}} unread).");
    }

    public string RenderWelcome(WelcomeModel model) => _welcome(model);
}
```

## 3. DotLiquid (Sandboxed `Drop` & Iteration Caps)

- **Cache compiled `Template` objects** from `Template.Parse(source)` and wrap
  parsing in `try/catch (SyntaxException)`.
- **Use `Drop` subclasses** (or explicit `Template.RegisterSafeType(typeof(T),
  ["PropA", "PropB"])`) to expose only whitelisted properties/methods. Never
  pass domain entities directly.
- **Cap loops**: Set `Template.DefaultMaxIterations` (and render timeout) so
  user-authored nested `{% for %}` loops cannot exhaust CPU.
- **Disable file-system access**: Leave `Template.FileSystem` unconfigured (or
  supply a strict in-memory allowlist `IFileSystem`) so `{% include %}` cannot
  read arbitrary server files.
- **Register filters at startup only**: `Template.RegisterFilter` mutates global
  static state; keep custom filters pure, allocation-bounded, and free of I/O.
- **Use `Hash.FromDictionary`** when assembling keys dynamically instead of
  relying solely on anonymous objects.

## 4. Fluid (Modern Liquid Alternative)

- `Fluid` uses a modern Liquid parser built on `Parlot`, offering stronger
  throughput and cleaner per-instance `TemplateOptions` than DotLiquid's static
  globals.
- Register allowed properties explicitly on `options.MemberAccessStrategy`,
  keep `options.FileProvider = new NullFileProvider()`, set `MaxSteps` /
  `MaxRecursion`, and pass a `CultureInfo.InvariantCulture` context.
- Reject oversized template source strings before parsing and cap rendered output
  length via a bounded `TextWriter`.

## 5. Universal Template Sandboxing Rules

- `[+]` Enforce `maxTemplateChars`, `maxOutputChars`, `maxLoopIterations`, and
  `maxIncludeDepth` (or disable includes entirely).
- `[+]` HTML-escape by default; verify every `WriteSafeString` / `raw` filter.
- `[+]` Pass dedicated immutable view-models containing zero secrets or CLR
  type handles (prevent reflection gadgets).
- `[+]` Disable disk/network `FileSystem`/`FileProvider` access on untrusted
  templates.
- `[+]` Use a size- and TTL-bounded cache for compiled templates (never an
  unbounded `ConcurrentDictionary`).
