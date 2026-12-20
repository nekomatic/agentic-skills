# Examples

Curated skeletons showing how the patterns from `references/` wire together across
`Microsoft.Extensions.AI` (`MEAI`), the official `ModelContextProtocol` C# SDK,
`.NET 10` Blazor Web Apps, and `OpenFeature` endpoint filters. Each folder is a
**subset of source files** for one focused capability -- not a complete runnable host
until packages and identity/LLM endpoints are configured in an external project.

All snippets target `.NET 9` or `.NET 10` (`C# 13--14`), use `internal sealed`
defaults where frameworks allow, explicit `CancellationToken`, zero
`null!`/`default!`/`!.`, `EnableSensitiveData = false`, stderr-only MCP stdio
logging, `IHttpClientFactory`, non-null Blazor form models, and strict HTML encoding.

| Folder | Pairs with reference |
| --- | --- |
| `meai_mcp_tool_server/` | `references/02_meai_mcp_01_ichatclient_and_middleware_order.md` and `references/02_meai_mcp_06_mcp_stdio_server_and_stderr_logs.md` |
| `blazor_ssr_interactive_stream/` | `references/03_blazor_web_01_dotnet10_pipeline_and_static_assets.md` and `references/03_blazor_web_05_editform_antiforgery_and_validation.md` |
| `openfeature_flag_filter/` | `references/04_openfeature_guide.md` and `references/04_feature_mgmt_guide.md` |

Read each folder alongside its paired reference. Namespaces use `Contoso.AiBlazor.*`
for clarity; adjust to your own namespace and pinned package versions before copying.
