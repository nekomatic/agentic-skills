# DESIGN.md -- Root UI Token Contract (Starter)

> Replace placeholder hex values and font families with your product brand
> tokens. Keep this file at repo root and load ONLY during UI / Blazor turns.

## 1. Brand & Aesthetic Intent

- **Tone**: Calm, high-contrast, utilitarian engineering UI (zero hype chrome).
- **Density**: Comfortable data-table readability; max 1 primary CTA per view.

## 2. Color Roles (`WCAG 2.2 AA` Contrast Verified)

| Token | Value | Role | Min Contrast Note |
| --- | --- | --- | --- |
| `--color-surface` | `#FFFFFF` | Primary page background | Base |
| `--color-surface-alt` | `#F3F4F6` | Subtle table/header tint | Base alt |
| `--color-border` | `#D1D5DB` | Flat divider (avoid nested shadows) | Structural |
| `--color-text` | `#111827` | Primary body copy | >= 15:1 on `#FFFFFF` |
| `--color-text-muted` | `#4B5563` | Secondary metadata | >= 7.5:1 on `#FFFFFF` |
| `--color-primary` | `#1D4ED8` | Primary action / link | >= 6.7:1 on `#FFFFFF` |
| `--color-focus` | `#1E40AF` | `:focus-visible` outline | >= 3:1 vs. adjacent |
| `--color-danger` | `#B91C1C` | Destructive / error state | Pair with icon/text |

## 3. Typography Scale

- **UI Sans**: `system-ui, -apple-system, "Segoe UI", sans-serif`
- **Code Mono**: `"Cascadia Code", ui-monospace, SFMono-Regular, monospace`
- **Scale**: `14px` dense metadata, `16px` body (`line-height: 1.5`), `20px` H3, `24px` H2, `30px` H1.

## 4. Spacing Grid & Elevation

- **Base grid**: `4px` (`8px`, `12px`, `16px`, `24px`, `32px`, `48px`).
- **Radii**: `4px` inputs, `6px` buttons, `8px` dialogs.
- **Borders over shadows**: Use `1px solid var(--color-border)` instead of nested card drop-shadows.

## 5. Accessibility & Interaction Rules (`WCAG 2.2 AA`)

- **SC 2.5.8 Target Size**: Minimum `24x24 CSS px` (`44x44px` on touch).
- **SC 2.4.11 Focus Not Obscured**: `scroll-padding-top` >= sticky header height.
- **Focus Ring**: `outline: 2px solid var(--color-focus); outline-offset: 2px;`
- **Icon Buttons**: Explicit `aria-label` required.
- **States**: Provide Loading, Empty, Error, and Success states for async views.
