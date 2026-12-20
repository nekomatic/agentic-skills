# 04. Content Negotiation, Custom Formatters & WebApiContrib (.NET 8--10)

Serve JSON, CSV, XML, MessagePack, or Protocol Buffers through standard HTTP
`Accept` header negotiation and URL format mappings on MVC controller APIs (or
custom negotiators on Minimal APIs).

## 1. Strict Negotiation Defaults

Always opt into explicit `406 Not Acceptable` responses so unsupported `Accept`
headers fail visibly instead of silently falling back to JSON:

```csharp
builder.Services.AddControllers(options =>
{
    options.RespectBrowserAcceptHeader = true;
    options.ReturnHttpNotAcceptable = true;

    // Order matters: keep JSON first so Accept: */* returns JSON
    options.OutputFormatters.RemoveType<StringOutputFormatter>();

    // Optional URL suffix mappings for [FormatFilter] (/api/products.csv)
    options.FormatterMappings.SetMediaTypeMappingForFormat("csv", "text/csv");
    options.FormatterMappings.SetMediaTypeMappingForFormat("xml", "application/xml");
    options.FormatterMappings.SetMediaTypeMappingForFormat("msgpack", "application/x-msgpack");
})
.AddXmlSerializerFormatters();
```

## 2. CSV Formatter (`WebApiContrib.Core.Formatter.Csv`)

Use `WebApiContrib.Core.Formatter.Csv` on existing controller APIs that need
CSV export/import alongside JSON without duplicating action logic:

```csharp
using WebApiContrib.Core.Formatter.Csv;

builder.Services.AddControllers(options =>
{
    options.RespectBrowserAcceptHeader = true;
    options.ReturnHttpNotAcceptable = true;
})
.AddCsvSerializerFormatters(new CsvFormatterOptions
{
    UseSingleLineHeaderInCsv = true,
    CsvDelimiter = ",",
    IncludeExcelDelimiterHeader = false,
    Encoding = System.Text.Encoding.UTF8
});
```

Restrict accepted input and output media types explicitly with `[Consumes]`
(returns `415 Unsupported Media Type`) and `[Produces]` (drives OpenAPI specs),
and force `Content-Disposition: attachment` on downloadable CSV responses:

```csharp
[ApiController]
[Route("api/reports")]
[FormatFilter]
internal sealed class ReportsController(IReportService reports) : ControllerBase
{
    [HttpGet("sales.{format?}")]
    [Produces("application/json", "text/csv")]
    public async Task<ActionResult<IReadOnlyList<SalesRow>>> GetSalesAsync(
        DateOnly start,
        DateOnly end,
        CancellationToken ct)
    {
        var rows = await reports.GetSalesAsync(start, end, ct);
        return Ok(rows);
    }

    [HttpGet("sales/download")]
    [Produces("text/csv")]
    public async Task<ActionResult<IReadOnlyList<SalesRow>>> DownloadAsync(
        DateOnly start,
        DateOnly end,
        CancellationToken ct)
    {
        var rows = await reports.GetSalesAsync(start, end, ct);
        var filename = $"sales_{start:yyyyMMdd}_{end:yyyyMMdd}.csv";
        Response.Headers.Append("Content-Disposition", $"attachment; filename=\"{filename}\"");
        return Ok(rows);
    }
}
```

Note on spreadsheet formula injection: neutralize untrusted CSV cell values
starting with `=`, `+`, `-`, or `@` before returning user-generated text.

## 3. Binary Formatters (MessagePack / Protobuf)

Implement **both** `InputFormatter` and `OutputFormatter` for binary media
types (`application/x-msgpack`, `application/x-protobuf`) so POST/PUT actions
accept the same wire format that GET actions emit:

- Guard `CanWriteType(Type? type)` and `CanReadType(Type type)` strictly (for
  example, `typeof(IMessage).IsAssignableFrom(type)` for Protobuf).
- Stream asynchronously using `cancellationToken` from
  `context.HttpContext.RequestAborted` and enforce request size limits to avoid
  unbounded `MemoryStream` buffering.
- Avoid `null!` / `!` reflection lookups in Protobuf input formatters -- cache
  typed `MessageParser<T>` instances instead.

## 4. Comparison Table

| Approach | Format Support | Pipeline | AOT Friendly | Trade-Off |
| --- | --- | --- | --- | --- |
| `WebApiContrib.Core` formatters | CSV, BSON, MsgPack, Protobuf | MVC formatters | `[-]` | Quick setup, tied to MVC |
| Custom `InputFormatter` / `OutputFormatter` | Any binary/text type | MVC formatters | `[-]` | Full control over buffering & limits |
| Minimal API `TypedResults.Stream` | Streaming CSV/JSON/binary | Minimal APIs | `[+]` | Zero-copy, explicit per endpoint |

## 5. Checklist

- `[ ]` `ReturnHttpNotAcceptable = true` enabled; JSON formatter remains first in `OutputFormatters`.
- `[ ]` Actions declare explicit `[Produces(...)]` and `[Consumes(...)]` attributes.
- `[ ]` Download endpoints set `Content-Disposition: attachment` and `X-Content-Type-Options: nosniff`.
- `[ ]` Untrusted CSV exports sanitize formula-injection prefixes (`=`, `+`, `-`, `@`).
- `[ ]` Integration tests send distinct `Accept` headers (`application/json`, `text/csv`, `application/yaml`) and assert `Content-Type` and `406`.
