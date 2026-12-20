# 10. Common Task Playbooks (.NET 8--10)

Short routing playbooks combining reference files for frequent ASP.NET Core
tasks. Open only the listed references for the playbook you are executing.

## Playbook A: New Versioned `.NET 10` Native AOT Minimal API

1. [00_baseline_net8_to_net10.md](00_baseline_net8_to_net10.md) -- confirm `net10.0` API availability and AOT-safe stack.
2. [05_native_aot_slimbuilder_and_rdg.md](05_native_aot_slimbuilder_and_rdg.md) -- configure `CreateSlimBuilder`, TLS decision, `RDG`, `JsonSerializerContext`, and `WarningsAsErrors`.
3. [02_minimal_apis_routing_and_groups.md](02_minimal_apis_routing_and_groups.md) & [02_minimal_apis_net10_validation.md](02_minimal_apis_net10_validation.md) -- build `MapGroup`, `static` handlers, `AddValidation`, and `UnmappedMemberHandling.Disallow`.
4. [02_minimal_apis_versioning_and_openapi.md](02_minimal_apis_versioning_and_openapi.md) -- wire `Asp.Versioning.Http` and build-time OpenAPI (`ApiDescription.Server`).
5. [09_testing_webapplicationfactory.md](09_testing_webapplicationfactory.md) -- assert `401`, IDOR, `400`, deprecation headers, and AOT binary smoke test.

Matching skeleton: `examples/minimal_api_versioned_aot/`.

## Playbook B: Harden an Existing `.NET 8/9` API & Upgrade to `.NET 10`

1. [03_middleware_order_and_forwarded_headers.md](03_middleware_order_and_forwarded_headers.md) -- fix middleware sequence, migrate `KnownNetworks` (`ASPDEPR005`) to `KnownIPNetworks`, convert scoped middleware to `IMiddleware`.
2. [03_middleware_exception_handler_and_problemdetails.md](03_middleware_exception_handler_and_problemdetails.md) -- centralize `AddProblemDetails` + `IExceptionHandler` with W3C `traceId` and strip `Detail`.
3. [03_middleware_rate_limiting_and_timeouts.md](03_middleware_rate_limiting_and_timeouts.md) & [03_middleware_output_cache_and_compression.md](03_middleware_output_cache_and_compression.md) -- enforce limits, timeouts, cache bounds, and BREACH defaults.
4. [09_style_and_antipatterns.md](09_style_and_antipatterns.md) -- run Pass 2 RFC 2119 sweep and Bad-to-Good diffs.

Matching skeleton: `examples/middleware_pipeline_hardened/`.

## Playbook C: Add a Large File Upload or Streaming Ingest Endpoint

1. [04_data_shapes_uploads_and_streaming.md](04_data_shapes_uploads_and_streaming.md) -- choose `MultipartReader` vs. `PipeReader` -> bounded `Channel`, enforce Kestrel/form limits, random temp names outside `wwwroot`, antiforgery.
2. [01_core_hosting_and_di.md](01_core_hosting_and_di.md) -- isolate background consumer scopes via `IServiceScopeFactory.CreateAsyncScope`.
3. [09_testing_webapplicationfactory.md](09_testing_webapplicationfactory.md) -- test oversized `413`, missing antiforgery `400`, and malformed compressed streams `400`.

Matching skeleton: `examples/streaming_file_upload/`.

## Playbook D: Stand Up a YARP Edge Proxy / BFF

1. [07_reverse_proxy_yarp_and_bff.md](07_reverse_proxy_yarp_and_bff.md) -- configure `LoadFromConfig` or `MapForwarder`, locked-down `SocketsHttpHandler`, SSRF origin allowlist, and identity-header scrubbing.
2. [06_identity_and_endpoint_authz.md](06_identity_and_endpoint_authz.md) -- harden `__Host-` cookie session, `POST` logout, and `RedirectHttpResult.IsLocalUrl`.
3. [03_middleware_order_and_forwarded_headers.md](03_middleware_order_and_forwarded_headers.md) -- set `KnownIPNetworks` and `ForwardLimit` before auth and `MapReverseProxy()`.

Matching skeleton: `examples/yarp_bff_proxy/`.

## Playbook E: Migrate Off Carter or Controllers to Minimal APIs / REPR

1. [10_architecture_decisions_and_diagnostics.md](10_architecture_decisions_and_diagnostics.md) -- record ADR selecting plain `MapGroup`, `Immediate.Apis`, or `FastEndpoints`.
2. [08_frameworks_carter.md](08_frameworks_carter.md) -- check `8.x--10.x` pin and replace `ICarterModule` with `IEndpointRouteBuilder` extensions.
3. [08_frameworks_immediate_apis.md](08_frameworks_immediate_apis.md) or [08_frameworks_fastendpoints.md](08_frameworks_fastendpoints.md) -- wire source-gen handlers, `DiscoveredTypes.All`, and route-prefix smoke tests.
4. [10_delivery_and_aot_migration_checklist.md](10_delivery_and_aot_migration_checklist.md) -- execute gated verification and rollback steps.

Matching skeleton: `examples/fastendpoints_repr_slice/`.

## Playbook F: Add Endpoint AuthZ, `MapIdentityApi` & `.NET 10` Passkeys

1. [06_identity_and_endpoint_authz.md](06_identity_and_endpoint_authz.md) -- configure `FallbackPolicy`, `IAuthorizationRequirementData`, `AddIdentityCore`, `MapIdentityApi`, and `IdentitySchemaVersions.Version3` passkeys.
2. [03_middleware_rate_limiting_and_timeouts.md](03_middleware_rate_limiting_and_timeouts.md) -- wrap `/auth` and passkey endpoints in a strict sliding-window rate limiter.
3. [09_testing_webapplicationfactory.md](09_testing_webapplicationfactory.md) -- test lockout, `401`, `403`, and `FakeTimeProvider` token/lockout expiration.
