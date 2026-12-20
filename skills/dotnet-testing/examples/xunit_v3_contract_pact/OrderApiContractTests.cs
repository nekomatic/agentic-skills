// MIT License - Original .NET 9 xUnit v3 + PactNet consumer contract test skeleton
using System.Net;
using AwesomeAssertions;
using PactNet;
using PactNet.Matchers;
using Xunit;

namespace Contoso.Testing.Contracts;

public sealed class OrderApiContractTests
{
    [Fact]
    public async Task GetOrder_Returns_Matching_Consumer_Contract()
    {
        var orderId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var pact = Pact.V4("OrderPortal", "OrderService", new PactConfig())
            .WithHttpInteractions();

        pact.UponReceiving("a request for an existing order")
            .Given("order 11111111-2222-3333-4444-555555555555 exists")
            .WithRequest(HttpMethod.Get, $"/api/orders/{orderId}")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new
            {
                orderId = Match.Type(orderId.ToString()),
                status = Match.Regex("Confirmed", "^(Pending|Confirmed|Shipped)$"),
                total = Match.Decimal(42.50m),
            });

        await pact.VerifyAsync(async ctx =>
        {
            using var httpClient = new HttpClient { BaseAddress = ctx.MockServerUri };
            var client = new OrderApiClient(httpClient);

            var result = await client.GetOrderAsync(orderId, TestContext.Current.CancellationToken);

            result.Should().NotBeNull();
            result?.Status.Should().Be("Confirmed");
        });
    }
}
