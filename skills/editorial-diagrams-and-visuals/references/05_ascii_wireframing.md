# 05. ASCII / Text Wireframing & UI Flow Specifications

## Contents

- [1. Fidelity Tiers & Alignment Rule](#1-fidelity-tiers--alignment-rule)
- [2. Six-Step Workflow](#2-six-step-workflow)
- [3. Example 1: Desktop Analytics Dashboard (Lo/Mid-Fi)](#3-example-1-desktop-analytics-dashboard-lomid-fi)
- [4. Example 2: Mobile Create Task Spec (Hi-Fi)](#4-example-2-mobile-create-task-spec-hi-fi)
- [5. Edge Cases & Accessibility Checklist](#5-edge-cases--accessibility-checklist)

## 1. Fidelity Tiers & Alignment Rule

- **Low-Fi**: Block layouts, content zones, and spatial hierarchy.
- **Mid-Fi**: Defined components, representative labels, proportions, spacing.
- **High-Fi**: Exact pixel/rem dimensions, typography, state annotations,
  validation rules, and responsive breakpoints.
- **Strict 7-bit ASCII cell alignment**: Draw borders with `+`, `-`, `|`, and
  controls with `[!]`, `[<]`, `[>]`, `[User]`, `[Cal]`, `*`, `^`, `v`. Avoid
  emojis, wide glyphs, and non-ASCII arrows that drift columns across fonts.

## 2. Six-Step Workflow

1. Clarify screen purpose, role in user flow, primary action, and platform.
2. Build the **Component Inventory** table (content, data, interactions).
3. Draft the **Low-Fi** block layout using placeholder names (`[Hero]`).
4. Elevate to **Mid-Fi** with real control types and representative labels.
5. Add **High-Fi** dimensions, states (hover/focus/error/disabled), and
   validation rules.
6. Document responsive behavior at mobile (`< 640px`), tablet (`640-1023px`),
   and desktop (`>= 1024px`), plus `>= 44x44px` mobile touch targets.

## 3. Example 1: Desktop Analytics Dashboard (Lo/Mid-Fi)

```text
+----------------------------------------------------------------------+
| LOGO   |  Dashboard                           [!]  [Jane Smith v]    |
+--------+-------------------------------------------------------------+
| > Dash |  +---------------+  +---------------+  +---------------+    |
|   Anal |  | Total Users   |  | Revenue       |  | Bounce Rate   |    |
|   Repr |  |    12,482     |  |    $48,250    |  |     34.2%     |    |
|   Sett |  |   ^ +8.3%     |  |   ^ +12.5%    |  |   v -2.1%     |    |
|        |  +---------------+  +---------------+  +---------------+    |
|        |  +-----------------------------------------------------+    |
|        |  | Sessions Over Time (Line Chart)                     |    |
|        |  |        ___/\      /\                                |    |
|        |  |      _/    \____/  \___                             |    |
|        |  |     Jan  Feb  Mar  Apr  May  Jun                    |    |
|        |  +-----------------------------------------------------+    |
|        |  Page            Views    Bounce   Avg Time                 |
|        |  --------------- -------- -------- ------------             |
|        |  /home           8,421    32.1%    2m 14s                   |
|        |  /pricing        3,892    28.7%    3m 42s                   |
|        |  [<] 1 2 3 ... 12 [>]                  Showing 1-10 of 47   |
+--------+-------------------------------------------------------------+
```

Responsive: `< 1024px` collapses sidebar to 48px icon rail; `< 640px` turns
sidebar into 4-icon bottom tab bar, stacks KPI cards, switches table to cards.

## 4. Example 2: Mobile Create Task Spec (Hi-Fi)

```text
+----------------------------------+
| [<] Back    Create Task          |  <- Top bar: 56px
+----------------------------------+
| Task Name *                      |  <- 14px/500
| +------------------------------+ |
| | Enter task name...           | |  <- 44px height
| +------------------------------+ |
| [!] Task name is required        |  <- 12px error, aria-describedby
| Priority                         |
| +------+---------+------+        |
| | Low  | *Med*   | High |        |  <- 36px segmented control
| +------+---------+------+        |
| [Cal]  Select due date...        |
| [User] Select team member...     |
| +------------------------------+ |
| |        Create Task           | |  <- 48px primary button
| +------------------------------+ |
+----------------------------------+
```

Validation: Task Name required (max 100 chars, error on blur); Description
optional (max 1000 chars, counter at 800+); Priority defaults to `Med`; Due
Date cannot be in the past.

## 5. Edge Cases & Accessibility Checklist

- `[ ]` Empty, loading/skeleton, offline/retry, and validation error states.
- `[ ]` Infinite scroll/pagination initial, loading, and end-of-list states.
- `[ ]` Minimal (1-word) and maximal (100-char) user-generated content tests.
- `[ ]` Role-based conditional actions labeled clearly (admin vs. viewer).
- `[ ]` Non-color text/icon indicators alongside status colors; `>= 44x44px`
  touch targets on mobile.
