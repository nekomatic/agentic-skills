# AWS Lambda Worker, Secrets Manager & GCP Cloud Run Identity

## Context

`temporalio/sdk-dotnet` (`main @ 90a14d2`, MIT) ships dedicated cloud integration packages:
- `Temporalio.Extensions.Aws.Lambda` (`TemporalLambdaWorker.cs`, **experimental**)
- `Temporalio.Extensions.Aws.SecretsManager` (`SecretsManagerPlugin.cs`, `SecretCache.cs`)
- `Temporalio.Extensions.Gcp.CloudRun.Id` (`CloudRunIdPlugin.cs`, **experimental**)

Use ambient cloud identities and cached secret retrieval instead of baking mTLS certificates or API keys into container images.

## 1. AWS Lambda Temporal Worker (`TemporalLambdaWorker`)

`TemporalLambdaWorker.CreateHandler` adapts a Temporal worker deployment version to an AWS Lambda invocation handler, resolving `temporal.toml` relative to `LAMBDA_TASK_ROOT` when `TEMPORAL_CONFIG_FILE` is not set.

```csharp
using Amazon.Lambda.Core;
using Temporalio.Common;
using Temporalio.Extensions.Aws.Lambda;

internal sealed class Function
{
    private static readonly Func<object?, ILambdaContext, Task> Handler =
        TemporalLambdaWorker.CreateHandler(
            version: new WorkerDeploymentVersion(deploymentName: "orders-lambda", buildId: "2026-04-01"),
            configure: options =>
            {
                // Register workflows/activities on options.WorkerOptions:
                options.WorkerOptions.AddWorkflow<OrderFulfillmentWorkflow>();
                options.WorkerOptions.AddAllActivities<PaymentActivities>(new PaymentActivities(new HttpClient()));
            });

    public Task FunctionHandler(object? input, ILambdaContext context) =>
        Handler(input, context);
}
```

## 2. AWS Secrets Manager Plugin (`SecretsManagerPlugin`)

`SecretsManagerPlugin` fetches and caches Temporal client credentials/mTLS certificates via AWS Secrets Manager (or the Lambda Parameters & Secrets Extension when running inside Lambda), keeping credentials out of environment variables and git.

```csharp
using Temporalio.Client;
using Temporalio.Extensions.Aws.SecretsManager;

internal static class SecretsManagerConnect
{
    public static async Task<TemporalClient> ConnectAsync(string targetHost, string ns)
    {
        var plugin = new SecretsManagerPlugin(new SecretsManagerExtensionOptions());

        return await TemporalClient.ConnectAsync(new TemporalClientConnectOptions(targetHost)
        {
            Namespace = ns,
            Plugins = [plugin]
        });
    }
}
```

> **Tip**: Upstream `TemporalLambdaWorker.LoadClientConnectOptions` can load credentials from Secrets Manager automatically; avoid registering duplicate `SecretsManagerPlugin` instances with the same plugin name.

## 3. GCP Cloud Run Worker Identity (`CloudRunIdPlugin`)

`CloudRunIdPlugin` queries the Cloud Run instance metadata server once at connect time, caches it thread-safely, and populates `TemporalClientConnectOptions.Identity` if not already explicitly set. Outside Cloud Run, `ConnectAsync` throws `InvalidOperationException` immediately (fail-fast).

```csharp
using Temporalio.Client;
using Temporalio.Extensions.Gcp.CloudRun.Id;

internal static class CloudRunConnect
{
    public static async Task<TemporalClient> ConnectAsync(string targetHost, string ns)
    {
        var options = new TemporalClientConnectOptions(targetHost)
        {
            Namespace = ns,
            // Only add CloudRunIdPlugin when running inside Cloud Run worker pools/services:
            Plugins = [new CloudRunIdPlugin()]
        };

        return await TemporalClient.ConnectAsync(options);
    }
}
```

## Checklist

- `[+]` Use `SecretsManagerPlugin` or ambient IAM/Workload Identity instead of plain env-var API keys or checked-in `.pem` files.
- `[+]` Guard `new CloudRunIdPlugin` behind an environment check (`K_SERVICE` / config flag) so local dev runs do not fail on missing GCP metadata endpoints.
- `[+]` Monitor Lambda remaining work budget (`LowWorkBudgetWarningThreshold` is `5s` upstream) so activities finish or fail gracefully before Lambda hard-kills the sandbox.
- `[-]` Do not instantiate a new `HttpClient` per Lambda invocation inside activities; reuse a static/DI-managed `IHttpClientFactory` or singleton client.
