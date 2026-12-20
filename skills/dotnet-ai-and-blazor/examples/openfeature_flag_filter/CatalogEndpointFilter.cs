// MIT License - Original .NET 9 fail-closed OpenFeature minimal-API endpoint filter
using Microsoft.AspNetCore.Http;
using OpenFeature;
using OpenFeature.Model;

namespace Contoso.AiBlazor.Flags;

internal sealed class CatalogEndpointFilter(IFeatureClient featureClient, string flagKey)
    : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var tenantId = context.HttpContext.User.FindFirst("tenant_id")?.Value ?? "anonymous";
        var evalContext = EvaluationContext.Builder()
            .SetTargetingKey(tenantId)
            .Build();

        // Fail closed (defaultValue: false) when provider is unreachable or unconfigured.
        var enabled = await featureClient.GetBooleanValueAsync(
            flagKey,
            defaultValue: false,
            context: evalContext,
            cancellationToken: context.HttpContext.RequestAborted);

        if (!enabled)
        {
            return TypedResults.NotFound();
        }

        return await next(context);
    }
}
