using Microsoft.Extensions.Options;
using Twilio.Security;

namespace Example.TwilioWebhook;

internal sealed record TwilioWebhookOptions(
    string AuthToken,
    string PublicBaseUrl);

internal sealed class TwilioSignatureEndpointFilter(
    IOptions<TwilioWebhookOptions> options) : IEndpointFilter
{
    private const string SignatureHeader = "X-Twilio-Signature";

    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        HttpRequest request = context.HttpContext.Request;
        CancellationToken ct = context.HttpContext.RequestAborted;

        if (!request.HasFormContentType)
        {
            return Results.BadRequest();
        }

        string signature = request.Headers[SignatureHeader].ToString();
        if (string.IsNullOrWhiteSpace(signature))
        {
            return Results.Unauthorized();
        }

        IFormCollection form = await request.ReadFormAsync(ct).ConfigureAwait(false);
        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in form)
        {
            parameters[entry.Key] = entry.Value.ToString();
        }

        string canonicalUrl =
            $"{options.Value.PublicBaseUrl.TrimEnd('/')}{request.Path}{request.QueryString}";

        var validator = new RequestValidator(options.Value.AuthToken);
        if (!validator.Validate(canonicalUrl, parameters, signature))
        {
            return Results.Unauthorized();
        }

        return await next(context).ConfigureAwait(false);
    }
}
