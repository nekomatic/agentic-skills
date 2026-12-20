# Data & Serialization Static Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Category | Condition Detected | Remediation |
| --- | --- | --- | --- | --- |
| `DATA001` | `ERROR` | Anti-Pattern | `*SqlRaw($"...")` interpolated SQL | Use parameterized `FromSql($"...")` / `ExecuteSql($"...")` |
| `DATA002` | `ERROR` | Anti-Pattern | Newtonsoft `TypeNameHandling.All/Auto/Objects/Arrays` | Remove polymorphic type handling; migrate to `System.Text.Json` |
| `DATA003` | `WARN` | Best Practice | `Path.Combine(..., file.FileName)` | Replace untrusted filename with server-generated GUID + allowlisted ext |
| `DATA004` | `WARN` | Anti-Pattern | `UseInMemoryDatabase` | Replace with `Testcontainers` real DB for relational fidelity |
| `DATA005` | `WARN` | Best Practice | `ids.Contains(...)` in query | Cap list length (e.g., `<= 1000` items) or use TVP/temp table |
| `DATA006` | `WARN` | Best Practice | `JsonConvert.DeserializeObject` | Prefer `System.Text.Json` + source-gen `JsonSerializerContext` |
| `DATA007` | `WARN` | Best Practice | `ToListAsync` without `AsNoTracking` | Add `.AsNoTracking` on read-only queries |
| `DATA008` | `WARN` | Best Practice | Mutable `{ get; set; }` property on `*Dto`/`*Request`/`*Response`/`*Command`/`*Query` type | Default to immutable `sealed record`, `required init`, and `IReadOnlyList<T>` / `ImmutableArray<T>` |

## False-Positive & Suppression Notes

- `DATA003` triggers even if `Path.GetFileName` was applied earlier; still prefer server-generated storage keys.
- `DATA007` is a file-level heuristic; ignore files that intentionally track entities in another method.
