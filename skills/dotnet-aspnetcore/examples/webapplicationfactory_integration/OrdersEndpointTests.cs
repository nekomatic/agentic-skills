using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace ApiIntegrationTests;

public sealed class OrdersEndpointTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public OrdersEndpointTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Anonymous_Request_Returns_401_Not_Redirect()
    {
        using var client = _factory.CreateAnonymousClient();
        using var response = await client.GetAsync("/api/orders?api-version=2.0", CancellationToken.None);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Unmapped_Json_Property_Returns_400()
    {
        using var client = _factory.CreateAuthorizedClient("user-a");
        using var body = new StringContent(
            "{\"sku\":\"SKU-1\",\"quantity\":2,\"isAdmin\":true}",
            Encoding.UTF8,
            "application/json");

        using var response = await client.PostAsync("/api/orders?api-version=2.0", body, CancellationToken.None);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Deprecated_Version_Emits_Deprecation_Header()
    {
        using var client = _factory.CreateAuthorizedClient("user-a");
        using var response = await client.GetAsync("/api/orders?api-version=1.0", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("api-deprecated-versions"));
    }

    [Fact]
    public async Task Cross_User_Access_Is_Rejected()
    {
        using var owner = _factory.CreateAuthorizedClient("user-a");
        using var other = _factory.CreateAuthorizedClient("user-b");

        using var created = await owner.PostAsJsonAsync(
            "/api/orders?api-version=2.0",
            new { sku = "SKU-9", quantity = 1 },
            CancellationToken.None);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var location = created.Headers.Location;
        Assert.NotNull(location);

        using var forbidden = await other.GetAsync(location, CancellationToken.None);
        Assert.True(forbidden.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound);
    }
}
