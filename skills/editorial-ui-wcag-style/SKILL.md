---
name: editorial-ui-wcag-style
description: >-
  Govern Blazor, Razor, and web UI styling with a root DESIGN.md token contract,
  anti-UI-slop hard gates, and WCAG 2.2 Level AA accessibility checks (SC 2.5.8
  24x24px targets, SC 2.4.11 focus visibility, 4.5:1 contrast, and axe-core). USE
  FOR: Pass 2 UI/accessibility reviews and bootstrapping DESIGN.md in .NET 8 to 10
  Blazor or web repos. DO NOT USE FOR: backend API style or prose anti-slop cleanup
  (use doc style anti slop).
license: MIT
allowed-tools: "Read Glob Grep"
compatibility: "Applies to .NET 8 to 10 Blazor, Razor Pages, MVC views, and web UIs."
metadata:
  style: style
  domain: ui-design-and-wcag22
  mode: pass-2-style-enforcement
  version: "1.0.0"
---

# UI Design Tokens (`DESIGN.md`), Anti-UI-Slop & `WCAG 2.2 AA`

Load a root [`DESIGN.md`](assets/DESIGN.md) token contract strictly during
UI/Blazor turns (**Layer 2**). Pair visual clarity with machine-verifiable
**`WCAG 2.2 AA`** invariants and CI `axe-core` checks.

## Normative Rules (`RFC 2119`)

1. UI repositories **MUST** define palette, type scale, spacing grid, radii,
 and focus tokens in a root `DESIGN.md` (copy starter from
 [DESIGN.md](assets/DESIGN.md)).
2. Normal text **MUST** meet **`>= 4.5:1`** contrast (`>= 3:1` for large text
 and UI component boundaries).
3. Interactive controls **MUST** meet **`WCAG 2.2 SC 2.5.8`**: minimum
 **`24x24 CSS px`** target size (`44x44px` preferred for touch).
4. Focused elements **MUST** meet **`WCAG 2.2 SC 2.4.11`** (Focus Not
 Obscured): visible `:focus-visible` ring and `scroll-padding-top` >= sticky
 header height.
5. UI views **SHOULD** keep **at most 1 primary CTA** per viewport section and
 avoid decorative badges that carry zero state.
6. Layouts **MUST NOT** emit generic AI-slop patterns (purple-gradient card
 grids, nested card-inside-card soup, low-contrast muted gray body text).
7. UI CI pipelines **SHOULD** run automated `axe-core` (via Playwright or
 `npx` runner -- never `npm`) on rendered routes.

## Positive Replacement Table

| Use This (`DESIGN.md` + `WCAG 2.2 AA`) | Instead Of (Generic AI UI Slop) |
| --- | --- |
| Explicit `--surface`, `--text`, `--primary` tokens | Ad-hoc purple-to-pink gradients everywhere |
| `min-width: 24px; min-height: 24px` (`44px` touch) | Tiny `14x14px` unlabeled icon buttons |
| `scroll-padding-top` + `:focus-visible` outline | `outline: none` + sticky header hiding focus |
| Flat hierarchy + 4px spacing grid | Nested card-in-card-in-card containers |
| `>= 4.5:1` contrast text on surface | Faint `#9CA3AF` body copy on `#FFFFFF` |
| State-bearing status tags with icon/text | Color-only or decorative filler badges |

## Scope Boundaries & Out-of-Scope Tasks

- Keep `DESIGN.md` out of backend-only API/worker turns to save context tokens.
- Harmonize tokens rather than blindly mixing `Apple HIG` and `Material 3`
 navigation chrome in one app.
- Keep prose voice hygiene out of scope here; follow dedicated domain rules for those areas.

## References & Provenance

- Detailed rubric and `axe-core` / Blazor notes: [style-rules.md](references/style-rules.md)
- Root token contract starter: [DESIGN.md](assets/DESIGN.md)
- Distilled from cross-source engineering best practices and official documentation.
