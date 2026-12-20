# Plan-Design, Plan-Execute & Read-Only Plan Review Gates

Enforce an explicit multi-turn boundary between **planning (`plan-design`)**
and **execution (`plan-execute`)**, plus read-only plan review and strict
telemetry separation.

## Lifecycle & State Machine

```text
[Planning Request / Plan Command]
          |
          v
  ACTIVE: plan-design (read-only + write plan doc ONLY)
     |          ^
     |          |  Follow-ups, wireframe tweaks, "looks good so far"
     +----------+  (remains strictly in plan-design!)
     |
     +-- Explicit "abandon/cancel" --> STOP immediately (no residual work)
     |
     +-- Explicit "proceed/execute/implement" --> ACTIVE: plan-execute
                                                      |
                                                      v
                                            All phases verified + report
```

Ambiguous encouragement ("looks good so far", "makes sense") **never** grants
execution approval.

## Allowed vs. Prohibited During `plan-design` / Plan Review

| Allowed | Prohibited |
| --- | --- |
| Read-only codebase research and dependency inspection | Creating, editing, or deleting production code, tests, or configs |
| Writing or updating the plan Markdown file itself | Running state-mutating commands, builds, installs, or git commits |
| Asking clarifying questions on open requirements | Delivering final end-goal artifacts ahead of approval |
| Non-mutating diagram/layout checks | Executing residual work after an explicit cancel/abandon |

## Prominent Plan Path Notification

Whenever saving a plan document:

1. Write the plan file to disk first.
2. Immediately display the full native OS path surrounded by backticks at the
   end of the response so the user can open it directly.

## Plan Execution Rules (`plan-execute`)

1. **Consult relevant domain guidance first** before modifying specialized files
   (UI, async/concurrency, testing, documentation/diagrams).
2. **Track used skills and MCP servers cumulatively** across execution turns.
3. **Maintain plan status fidelity** (updating `[ ]` -> `[+]` as milestones are
   verified) and follow planned order unless a dependency forces reordering.
4. **Strict telemetry separation**: NEVER insert `Skills used:` or `MCPs used:`
   blocks inside plan Markdown files, source comments, or commit messages.
   Report them strictly in the chat response.

## Mandatory Chat-Response Footers

During `plan-design`:

```markdown
Plan Document: `{native-path-to-plan-file}`

---
**Skills used:**
- `plan-design`
- `{other-skill}`

**MCPs used:**
- `{mcp-server-or-None}`
```

During `plan-execute`:

```markdown
Executed Plan: `{native-path-to-plan-file}`

---
**Skills used during implementation:**
- `plan-execute`
- `{specialist-skill}`

**MCPs used during implementation:**
- `{mcp-server-or-None}`
```

## Gotchas

- `[-]` Treating scoping research as execution (for a research task, planning
  defines how to investigate; running the full investigation is execution).
- `[-]` Writing sample production implementations inside the plan file.
- `[-]` Leaking agent telemetry sections into exported plan artifacts.
