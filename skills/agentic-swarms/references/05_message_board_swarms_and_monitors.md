# Message-Board Swarms, Stall Monitors & Failure Modes

For open-ended multi-role collaboration (builders, verifiers, governance),
event-driven message-board swarms work well **only** when wakeup etiquette,
disjoint ownership, and stall recovery are enforced strictly.

## Peer-to-Peer `@mention` Protocol

- **Treat `@name` as a doorbell, never a CC.** Every `@mention` wakes that
  agent and consumes a generation.
- **Reserve `@all` for shared invariants** (schema changes, stop-the-line
  rules, plan pivots) -- never routine status chatter.
- **Zero filler messages.** Skip greetings and "acknowledged" replies. First
  post is a claim, question, or result; final post starts with `[done]`.
- **Event-driven sleep cursor.** Park on the highest *read* sequence number
  (`since={last_read_seq}`), **never** the unread board head, so messages
  arriving mid-turn are never slept through.
- **Reference by sequence ID.** Cite `#42` instead of re-quoting large payloads
  into every member's context.

## Read-Only Stall Monitor Charter

Long-running async swarms can deadlock silently when a handoff drops an
`@mention`. Attach a lightweight timer-driven monitor:

- **Strictly read-only:** never edits files, reassigns ownership, or does
  worker tasks itself.
- **Rate-limited:** emits **at most 1 alert per 3 ticks** when zero board
  progress and zero active working members are observed.
- **Targeted wake:** pings only the **single actor** holding the blocked step
  (never `@all`).
- **Auto-dormant:** stops permanently once all tracked tasks post `[done]`.

## Six Critical Swarm Failure Modes & Fixes

| # | Failure Mode | Symptom | Fix |
| ---: | --- | --- | --- |
| 1 | Ephemeral workspace loss | Worker edits vanish after teardown | Merge/land `share` or `branch` commits **before** `kill` |
| 2 | Unaddressed message silence | Handoff posted without `@name`; swarm stalls | Name single `@next-actor` + attach stall monitor |
| 3 | Stale `since` cursor | Worker skips message posted mid-turn | Park on highest *read* `seq`, never board `head` |
| 4 | Shared-file race | Two workers overwrite same index | Disjoint file ownership + single governance owner |
| 5 | Coordinator CC storm | Every peer update wakes coordinator | Tag next peer directly; tag coordinator on `[done]` or blocker |
| 6 | Forgotten helper leak | Killed parent leaves helpers burning quota | Track spawned helpers; terminate after integrating results |

## RFC 2119 Style Checklist

- [+] Lowest viable rung selected on the 8-rung escalation ladder.
- [+] Disjoint file ownership; shared indexes updated in one sequential pass.
- [+] Independent read-only verifier separated from author.
- [+] Every handoff tags one `@next-actor`; zero filler acknowledgments.
- [+] Stall monitor strictly read-only, `<= 1 alert / 3 ticks`, dormant on `[done]`.
- [+] `share`/`branch` workspaces landed prior to teardown; helpers cleaned up.
