# UI Design Tokens, Anti-UI-Slop & `WCAG 2.2 AA` Rules

Source provenance: and.

## 1. Machine-Verifiable `WCAG 2.2 Level AA` Gates

- **Contrast**: `>= 4.5:1` normal text; `>= 3:1` large text (`>= 18pt` / `14pt`
 bold) and interactive component borders/icons.
- **SC 2.5.8 Target Size (Minimum)**: Every clickable button, link icon, or
 input trigger measures at least **`24x24 CSS px`** (target `44x44px` on
 touch layouts).
- **SC 2.4.11 Focus Not Obscured (Minimum)**: Keyboard-focused controls stay
 visible above sticky headers, bottom bars, and cookie banners. Set
 `scroll-padding-top` to match fixed header height.
- **Focus Indicator**: Never set `outline: none` without a clear high-contrast
 `:focus-visible` ring.
- **Non-Color Indicators**: Status errors and badges pair color with text or
 icons.

## 2. Anti-UI-Slop Hard Gates

Flag and remove:
1. Unrequested neon/purple gradients over neutral dashboard chrome.
2. Nested card soup (`border` + `shadow` + `rounded` inside another card).
3. Decorative pill badges conveying no real status or filter action.
4. Multiple competing primary buttons on the same view.
5. Low-contrast placeholder-style body copy or missing empty/error/loading states.

## 3. Blazor / Razor CSS Baseline

```css
:root {
  scroll-padding-top: 4.5rem;
}

button, a, [role="button"] {
  min-width: 24px;
  min-height: 24px;
}

:focus-visible {
  outline: 2px solid var(--color-focus);
  outline-offset: 2px;
}
```

Ensure Blazor `IconButton` components carry explicit `aria-label` attributes
and `EditForm` validation summaries link errors via `aria-describedby`.

## 4. Automated CI Check (`axe-core`)

Run Playwright + `axe-core` against rendered routes in CI to catch contrast,
label, landmark, focus, and target-size regressions before merge.

## 5. Pass 2 UI & Accessibility Checklist

- [ ] Root `DESIGN.md` exists and matches CSS custom properties.
- [ ] All text meets `>= 4.5:1` (`>= 3:1` large/UI) contrast.
- [ ] Interactive targets measure `>= 24x24 CSS px` (`SC 2.5.8`).
- [ ] Focused elements stay unobscured (`SC 2.4.11`) with visible `:focus-visible`.
- [ ] Every icon-only button defines `aria-label`.
- [ ] Zero nested card soup or decorative meaningless badges.
- [ ] Loading, empty, and error states are explicitly designed.
- [ ] `axe-core` CI check passes with zero serious/critical violations.
