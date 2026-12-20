# Socratic Brainstorming & 100-Point PRD Clarity Scoring

## Contents

- [Socratic Brainstorming Protocol](#socratic-brainstorming-protocol)
- [Size the Work & Written Design](#size-the-work--written-design)
- [Optional Visual Companion](#optional-visual-companion)
- [100-Point PRD Requirements Clarity Rubric](#100-point-prd-requirements-clarity-rubric)
- [Clarification Loop & PRD Skeleton](#clarification-loop--prd-skeleton)
- [Red Flags](#red-flags)

## Socratic Brainstorming Protocol

When a request leaves something non-trivial unsettled, understand *what* the
user wants and *why* before building:

1. **Look before you ask.** Read referenced files, specs, and connected modules
   until you can explain how the relevant area works today. Never ask what the
   project already answers.
2. **Echo or open cleanly.**
   - If the user already wrote a spec or detailed request: summarize it in ~200
     words (intent, audience, relevant current state, any conflict or cheaper
     path found), invite corrections, and ask **one** high-leverage question.
   - If the request is vague: ask **one** open question explaining what its
     answer changes about what you build.
   - If they did not explicitly ask for brainstorming, include a light one-line
     offer to proceed with stated defaults if they prefer.
3. **One question per message, open questions first.** Avoid steering with
   premature option menus. Surface implicit choices (language, platform, data
   store) explicitly as your proposal so they can reject them.
4. **Ground to cover (naturally, never as a questionnaire script):** kind of
   artifact, why now and success criteria, goals/non-goals/anti-goals, prior
   art, current state, and critical details.
5. **Offer recon and throwaway spikes.** Propose deeper repo inspection or a
   time-boxed throwaway spike when empirical proof beats speculation. Spikes
   stay labeled throwaway; keeping what a spike produced returns through the
   design gate.
6. **Lay out 2--3 real approaches before writing the design doc.** Compare
   trade-offs grounded in the actual codebase, recommend one with rationale,
   and wait for the user to pick.
7. **Play back chunks as you go.** Separate what the user stated from what you
   proposed, ending each chunk by asking what is wrong or missing.

## Size the Work & Written Design

| Size | Design Doc | Review |
| --- | --- | --- |
| Small change | Short (1--2 lines per section) | Goes directly to user |
| Project | Full written design | Fresh read-only builder check before handoff |

Every design doc covers: intent and why, goals/non-goals/anti-goals,
constraints, considered approaches and chosen trade-off, decided parts of the
how, and what remains left to the builder.

**Hard gate:** Nothing is built (no product code, scaffolding, installs, or
implementation skills) until the user approves the written design doc. Only
explicit opt-out or an approved throwaway spike bypasses this gate.

**Builder check (projects):** Have a fresh read-only reviewer read the design
doc and list unanswered questions. Sort them into: *answered already* (fold in),
*minor* (settle and mark as your call), and *theirs* (bring in one prioritized
message before final handoff).

## Optional Visual Companion

Offer a visual/HTML mockup **once, just-in-time** when seeing beats reading
(UI layouts, multi-screen flows, spatial arrangements, architecture diagrams).
Stay in plain text for conceptual trade-offs, API contracts, data models, and
requirements Q&A. Keep wireframes semantic and structural rather than polishing
visual styling prematurely.

## 100-Point PRD Requirements Clarity Rubric

For vague feature requests ("add login", "create dashboard") lacking stack,
constraints, acceptance criteria, or boundaries, run systematic clarification
until the clarity score reaches **`>= 90/100`**. Do **not** activate when exact
file paths, snippets, or clear bug repros are already provided.

| Category | Max Points | Breakdown |
| --- | ---: | --- |
| Functional Clarity | 30 | Clear inputs/outputs (10), user interaction (10), success criteria (10) |
| Technical Specificity | 25 | Stack (8), integration points (8), constraints (9) |
| Implementation Completeness | 25 | Edge cases (8), error handling (9), data validation (8) |
| Business Context | 20 | Problem statement (7), target users (7), success metrics (6) |

## Clarification Loop & PRD Skeleton

- Ask **2--3 targeted questions per round** focused on the largest score gaps.
- After each answer, report `Score Update: X/100 -> Y/100`, newly clarified
  points, and remaining gaps.
- Once score `>= 90`, write the PRD (for example `prds/{feature}-v1.0-prd.md`)
  with:
  1. **Requirements Description**: background, core features, boundaries,
     inputs/outputs, validation rules, edge cases.
  2. **Design Decisions**: architecture choice, components, storage, interfaces,
     constraints, risk assessment.
  3. **Acceptance Criteria**: checklistable functional, quality, security, and
     user acceptance criteria (`[ ]`).
  4. **Execution Phases**: preparation, core build, integration/testing,
     deployment, with deliverables.

## Red Flags

- Offering steering option menus before letting the user describe intent.
- Silently choosing defaults without naming them aloud.
- Jumping to the design doc before laying out approaches.
- Treating "sounds good" to a high-level idea as approval of an unwritten doc.
- Generating a PRD before reaching `>= 90/100` clarity score.
- Keeping throwaway spike code in production without passing back through the gate.
