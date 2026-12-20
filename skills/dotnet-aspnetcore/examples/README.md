# Examples

Curated, 100% original ASP.NET Core (`.NET 8--10`) feature skeletons showing how
the patterns in `references/` wire together end to end. Each folder is a
**focused subset of source files** for one feature -- not a standalone compiled
solution.

Read each folder alongside its paired reference. Every snippet follows
`internal sealed` defaults, immutable DTOs (`sealed record`, `required init`),
explicit `CancellationToken` propagation, fail-closed authorization, and zero
unflagged `null!` / `default!` / `!.` suppressions.

| Folder | Pairs With Reference | Key APIs Demonstrated |
| --- | --- | --- |
| `minimal_api_versioned_aot/` | `02_minimal_apis_net10_validation.md`, `02_minimal_apis_versioning_and_openapi.md`, `05_native_aot_slimbuilder_and_rdg.md` | `CreateSlimBuilder`, `MapGroup`, `TypedResults`, `AddValidation`, `JsonSerializerContext`, `Asp.Versioning.Http` |
| `middleware_pipeline_hardened/` | `03_middleware_order_and_forwarded_headers.md`, `03_middleware_exception_handler_and_problemdetails.md`, `03_middleware_rate_limiting_and_timeouts.md` | Canonical order, `KnownIPNetworks`, `IMiddleware`, `IExceptionHandler`, `AddRateLimiter` |
| `streaming_file_upload/` | `04_data_shapes_uploads_and_streaming.md`, `01_core_hosting_and_di.md` | Bounded `MultipartReader`, `PipeReader` -> `Channel`, `BackgroundService`, antiforgery |
| `yarp_bff_proxy/` | `07_reverse_proxy_yarp_and_bff.md`, `06_identity_and_endpoint_authz.md` | `MapForwarder`, locked-down `SocketsHttpHandler`, `HttpTransformer`, identity scrubbing, health probes |
| `webapplicationfactory_integration/` | `09_testing_webapplicationfactory.md` | Authenticated `WebApplicationFactory`, `FakeTimeProvider`, `AllowAutoRedirect = false`, IDOR/validation assertions |
| `fastendpoints_repr_slice/` | `08_frameworks_fastendpoints.md` | REPR vertical slice, `Validator`, `DiscoveredTypes.All`, `SerializerContext` |

Note: These skeletons are design templates. Re-verify package versions and
target `net8.0` / `net9.0` / `net10.0` compatibility inside a real host project
before deploying (do not claim compilation or runtime execution from these
files alone).
