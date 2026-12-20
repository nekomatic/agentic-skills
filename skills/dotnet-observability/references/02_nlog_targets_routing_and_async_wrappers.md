# 02. NLog Targets, Routing, and Async Wrappers

Use NLog when an application relies on declarative XML routing rules (sending
different severities/namespaces to different targets) or hot-reloaded
`nlog.config` files. For new `.NET 8--10` projects, always inject `ILogger<T>`
and bridge via `NLog.Extensions.Logging` rather than calling static
`LogManager.GetCurrentClassLogger()` directly in business classes.

## 1. ASP.NET Core Integration and Shutdown Flush

Load configuration early, clear default providers, attach `UseNLog()`, and
always flush buffered async targets via `LogManager.Shutdown()` in `finally`.

```csharp
using NLog;
using NLog.Web;

var logger = LogManager.Setup()
    .LoadConfigurationFromAppSettings()
    .GetCurrentClassLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Logging.ClearProviders();
    builder.Host.UseNLog();

    var app = builder.Build();
    app.MapGet("/ping", () => Results.Ok("ok"));
    await app.RunAsync();
}
catch (Exception ex)
{
    logger.Error(ex, "Host stopped because of an unhandled exception");
    throw;
}
finally
{
    LogManager.Shutdown();
}
```

## 2. Hardened `nlog.config` Routing & `AsyncWrapper`

Key configuration invariants:
- Wrap **file, database, and network targets** with `xsi:type="AsyncWrapper"` so
  I/O waits never block request threads.
- Set `archiveAboveSize` and `maxArchiveFiles` on every file target to cap disk
  usage (for example 10 MB per file, 10--30 archives).
- Set `final="true"` on noisy framework rules so `Microsoft.*` Info/Debug events
  never hit expensive targets.
- Enable `throwConfigExceptions="true"` in development/CI so typos fail fast
  instead of silently dropping logs.

```xml
<?xml version="1.0" encoding="utf-8" ?>
<nlog xmlns="http://www.nlog-project.org/schemas/NLog.xsd"
      xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
      autoReload="true"
      throwConfigExceptions="false">

  <targets>
    <target name="console" xsi:type="Console"
            layout="${longdate}|${level:uppercase=true}|${logger}|${message}${onexception:inner=${newline}${exception:format=tostring}}" />

    <target name="asyncJsonFile" xsi:type="AsyncWrapper" queueLimit="10000" overflowAction="Discard">
      <target xsi:type="File"
              fileName="logs/app-${shortdate}.json"
              archiveAboveSize="10485760"
              maxArchiveFiles="14">
        <layout xsi:type="JsonLayout" includeEventProperties="true">
          <attribute name="time" layout="${longdate}" />
          <attribute name="level" layout="${level:uppercase=true}" />
          <attribute name="logger" layout="${logger}" />
          <attribute name="correlationId" layout="${mdlc:item=CorrelationId}" />
          <attribute name="message" layout="${message}" />
          <attribute name="exception" layout="${exception:format=tostring}" />
        </layout>
      </target>
    </target>
  </targets>

  <rules>
    <logger name="Microsoft.*" maxlevel="Info" final="true" />
    <logger name="System.Net.Http.HttpClient.*" maxlevel="Info" final="true" />
    <logger name="*" minlevel="Info" writeTo="console" />
    <logger name="*" minlevel="Debug" writeTo="asyncJsonFile" />
  </rules>
</nlog>
```

> Use `overflowAction="Discard"` (or `Grow` only with strict limits) on
> `AsyncWrapper` in web APIs so a stalled disk cannot block request threads or
> exhaust memory.

## 3. Async-Safe Scoped Context (`MDLC`)

Always use `MappedDiagnosticsLogicalContext` (`${mdlc:item=...}`) -- never
legacy `MappedDiagnosticsContext` (`MDC`), which is thread-bound and leaks or
drops properties across `async`/`await`.

```csharp
using (MappedDiagnosticsLogicalContext.SetScoped("CorrelationId", correlationId))
{
    logger.LogInformation("Processing shipment {ShipmentId}", shipmentId);
}
```

## 4. Target Selection Table

| Target | Async Wrapper Needed | Notes |
| --- | --- | --- |
| `Console` / `ColoredConsole` | No | Preferred stdout sink for containers |
| `File` (`JsonLayout`) | Yes | Always cap `archiveAboveSize` and `maxArchiveFiles` |
| `Database` | Yes | Never interpolate SQL; use `<parameter>` bindings |
| `Network` / Syslog | Yes | Require TLS for non-loopback endpoints |
| `Null` | No | Useful for benchmarking overhead |

## Checklist

- [+] Bridge NLog behind `ILogger<T>` via `NLog.Extensions.Logging`.
- [+] Wrap file, database, and network targets with `AsyncWrapper`.
- [+] Use `MappedDiagnosticsLogicalContext` (not `MDC`) for async scopes.
- [+] Cap file archive size/count and add `final="true"` on framework noise rules.
- [+] Call `LogManager.Shutdown()` in `finally` or on `ApplicationStopping`.
- [-] Never hardcode database credentials in `nlog.config`; bind via `${configsetting:...}` or environment variables.
