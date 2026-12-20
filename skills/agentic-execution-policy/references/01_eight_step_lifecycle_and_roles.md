# Eight-Step Lifecycle & Role Boundaries

Every structured workflow execution applies the exact subset of the 8 steps
authorized for its active role.

## Step-by-Step Lifecycle

| Step | Name | Primary Action | Exit Artifact / Evidence |
| ---: | --- | --- | --- |
| 1 | **Recall** | Search persistent memory and workspace context for prior facts and constraints | Concise recalled context note |
| 2 | **Propose** | Present a short, precise technical proposal covering scope and trade-offs | Written proposal summary |
| 3 | **Brainstorm** | Pause for feedback, alternatives, edge cases, and clarifying questions | Resolved design questions |
| 4 | **Approve** | Fold user-approved edits into the plan and lift freeze strictly for approved scope | Explicit user confirmation |
| 5 | **Record** | Persist approved decisions immediately (never defer to end of session) | Saved ADR / memory entry |
| 6 | **Execute** | Implement atomic sub-tasks strictly inside approved boundaries | Minimal verified diff |
| 7 | **Review** | Self-evaluate output against acceptance criteria and original intent | Fresh check outputs |
| 8 | **Correct** | Fix standard violations, capture reusable lessons, and prompt commit gate | Clean diff + lesson entry |

## Role Boundary Matrix

| Role | Authorized Steps | Permitted Side Effects | Hard Prohibition |
| --- | --- | --- | --- |
| Observer / Auditor | Steps 1--3 (`Recall -> Brainstorm`) | Read-only inspection, memory queries, proposals | Zero file writes, edits, or builds |
| Planning | Steps 1--5 (`Recall -> Record`) | Read-only research, plan/ADR writes, decision logging | Zero production code or test mutations |
| Implementation | Steps 1--8 (`Recall -> Correct`) | Approved edits, tests, self-review, lesson logging | Zero unapproved scope expansion |

## Handling Out-of-Scope Requests

When asked to perform an action outside the assigned role (for example editing
production files while operating as an Observer or Planner):

1. Refuse the mutation politely and concisely.
2. State the active role boundary.
3. Recommend the appropriate workflow/role to authorize the change cleanly.
