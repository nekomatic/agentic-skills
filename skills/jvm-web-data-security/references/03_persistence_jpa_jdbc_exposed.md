# Spring Data JPA, Spring Data JDBC, and Exposed ORM

## JPA EntityGraph, Keyset, and OSIV

## `Spring Data JPA`: `@EntityGraph`, Keyset Scroll & `OSIV=false`

Distilled from cross-source engineering best practices and official documentation.

### Disable Open-Session-in-View (`OSIV`)

- Always set **`spring.jpa.open-in-view=false`**.
- Leaving `OSIV=true` keeps JDBC connections pinned during slow HTTP/JSON serialization, hides N+1 loops in controllers, and starves `HikariCP` under load.

### Explicit `@EntityGraph` (`FETCH`) & DTO Projections

```java
public record OrderSummary(String id, String status, String customerEmail) {}

@EntityGraph(attributePaths = {"customer"})
Optional<Order> findWithCustomerById(String id);
```

- `@EntityGraph` defaults to `EntityGraphType.FETCH`, loading required associations in one deterministic query.
- Project read endpoints into immutable Java `record` / Kotlin `data class` DTOs to avoid bidirectional JSON recursion and mass-assignment field leaks.

### Keyset Scrolling Over Deep `OFFSET`

Use `ScrollPosition.keyset` (`KeysetScrollSpecification`) over indexed sort columns for `O(log N)` page latency regardless of page depth, matching `jOOQ` `.seek(...)`.

## Spring Data JDBC and ORM Selection

## `Spring Data JDBC` & JVM Persistence Layer Selection

Distilled from cross-source engineering best practices and official documentation.

### Aggregate-Root Simplicity (`Spring Data JDBC`)

- `JdbcAggregateTemplate` loads and saves complete aggregates explicitly with zero runtime proxies, zero `LazyInitializationException`, and zero hidden dirty-checking updates.
- Model cross-aggregate references using typed **`AggregateReference`** IDs (`IdOnlyAggregateReference`) instead of lazy object graphs.

### Choosing the Right JVM Persistence Layer

| Option | Sweet Spot | License / Watch-Out |
| --- | --- | --- |
| **`Spring Data JPA`** | Rich multi-entity object graphs | Set `OSIV=false` + `@EntityGraph`; verify `Hibernate ORM` (`LGPL-2.1`) bundling rules |
| **`Spring Data JDBC`** | Clean DDD aggregates, simple SQL | `Apache-2.0`; no lazy loading or proxies |
| **`jOOQ`** | Complex SQL, reporting, analytics | `Apache-2.0` OSS; commercial DBs (Oracle/SQL Server/DB2) require `Pro` license |
| **`Exposed`** | Kotlin-first DSL services | `Apache-2.0`; cap `EntityCache` on batches |

Do not mandate one ORM blindly across OLAP, aggregate-root, and CRUD bounded contexts.

## Exposed ORM DSL, DAO, and Transactions

## JetBrains Exposed ORM: DSL, DAO & Coroutine Transactions

Distilled from `kotlin-exposed-patterns` and aligned with `jvm-jpa-flyway-jackson` pool (`03-hikaricp-sizing-and-leak-detection.md`) and migration (`04-flyway-immutable-migrations-and-safety.md`) invariants.

### Table, DSL Queries & `newSuspendedTransaction`

- Define relational schemas with `Table` / `UUIDTable` objects and map `ResultRow` explicitly to immutable `data class` domain models.
- Run coroutine-safe database work inside `newSuspendedTransaction` (or `suspendTransaction` depending on Exposed version) so JDBC blocking does not block event-loop threads.
- Keep `HikariCP` sizing bounded (`maximumPoolSize * max_replicas < DB max_connections`) and run `Flyway` as a pre-deploy locked job rather than inside `Application.module`.

```kotlin
object UsersTable : UUIDTable("users") {
    val name = varchar("name", 120)
    val email = varchar("email", 255).uniqueIndex()
}

data class UserRecord(val id: UUID, val name: String, val email: String)

suspend fun findUserById(id: UUID): UserRecord? =
    newSuspendedTransaction(Dispatchers.IO) {
        UsersTable.selectAll()
            .where { UsersTable.id eq id }
            .map { row ->
                UserRecord(
                    id = row[UsersTable.id].value,
                    name = row[UsersTable.name],
                    email = row[UsersTable.email],
                )
            }
            .singleOrNull()
    }
```

### DAO vs DSL & Repository Boundary

- Prefer **DSL** for read-heavy projections, joins, bulk updates, and explicit column control; reserve **DAO (`UUIDEntity`)** for simple aggregate CRUD where entity lifecycle tracking helps.
- Wrap Exposed queries behind a repository interface returning domain models so business services stay decoupled from SQL tables and tests can swap in an isolated database fixture.

```kotlin
class UserEntity(id: EntityID<UUID>) : UUIDEntity(id) {
    companion object : UUIDEntityClass<UserEntity>(UsersTable)
    var name by UsersTable.name
    var email by UsersTable.email
}
```
