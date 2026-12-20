# Examples

Curated skeletons showing how the patterns from `references/` wire together across
Microsoft Orleans, Temporal .NET SDK, and Redis fenced locking with transactional
outbox persistence. Each folder is a **subset of source files** for one focused
capability -- not a complete runnable cluster solution.

All snippets target `.NET 9` or `.NET 10` (`C# 13--14`), use `internal sealed`
defaults where framework contracts allow, immutable `sealed record` payloads,
explicit `CancellationToken`, and zero `null!`/`default!`/`!.`. Do not assume
compilation or cluster execution without restoring packages in an independent host.

| Folder | Pairs with reference |
| --- | --- |
| `orleans_grain_reminder/` | `references/02_orleans_01_grains_interfaces_and_clustering.md` and `references/02_orleans_02_persistence_journaling_and_reminders.md` |
| `temporal_deterministic_workflow/` | `references/03_temporal_01_workflows_activities_and_hosting.md` and `references/03_temporal_02_deterministic_replay_and_versioning.md` |
| `redis_fencing_lock_outbox/` | `references/07_redis_locks_01_multiplexer_tls_acl_and_resp3.md` and `references/07_redis_locks_07_distributedlock_providers_and_fencing.md` |

Read each folder alongside its paired reference. Namespaces use
`Contoso.Distributed.*` for clarity; adjust to your own namespace before copying.
