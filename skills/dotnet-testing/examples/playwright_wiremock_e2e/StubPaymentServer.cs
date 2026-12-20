// MIT License - Original .NET 9 WireMock.Net dynamic-port payment stub skeleton
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Contoso.Testing.E2e;

internal sealed class StubPaymentServer : IDisposable
{
    private readonly WireMockServer _server = WireMockServer.Start();

    public string BaseUrl => _server.Url ?? string.Empty;

    public void StubAuthorizedCharge(string referenceId)
    {
        _server
            .Given(Request.Create().WithPath("/payments/charge").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBodyAsJson(new { status = "Authorized", referenceId }));
    }

    public int ChargeRequestCount() =>
        _server.FindLogEntries(Request.Create().WithPath("/payments/charge").UsingPost()).Count();

    public void Dispose() => _server.Dispose();
}
