# Examples

Original integration skeletons showing how JVM security, transport, persistence,
migration, and serialization patterns from `references/` wire together. Each folder is a
partial source subset -- not a buildable project -- and is never compiled or executed
inside this repository.

| Folder | Pairs with reference |
| --- | --- |
| `spring_security_oauth2_gateway/` | `references/01_security_oauth2_oidc_csrf.md` and `references/02_grpc_netty_okhttp_gateway.md` |
| `grpc_netty_okhttp_client/` | `references/02_grpc_netty_okhttp_gateway.md` |
| `jpa_flyway_jackson3/` | `references/03_persistence_jpa_jdbc_exposed.md`, `references/04_hikaricp_flyway_migrations.md`, and `references/05_serialization_jackson3_kotlinx.md` |

Package names use `com.example.<feature>`. Adjust coordinates, issuer URIs, certificate
paths, and database connection parameters before using in a host service.
