using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HttpQueryNet11.Api.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HttpQueryNet11.Tests;

/// <summary>
/// Integration tests that prove HTTP QUERY actually works end-to-end in ASP.NET Core on .NET 11.
/// </summary>
public sealed class HttpQueryTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly HttpMethod Query = new("QUERY");

    private HttpClient CreateClient() => factory.CreateClient();

    private static HttpRequestMessage CreateQueryRequest(string url, TransactionFilter filter)
        => new(Query, url) { Content = JsonContent.Create(filter) };

    [Fact]
    public async Task Query_binds_the_body_and_applies_the_filter()
    {
        using var client = CreateClient();
        using var request = CreateQueryRequest(
            "/api/transactions",
            new TransactionFilter { Statuses = ["completed"], Sort = "-amount", PageSize = 5 });

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadFromJsonAsync<PagedResult<Transaction>>();
        Assert.NotNull(page);
        Assert.Equal(5, page!.PageSize);
        Assert.NotEmpty(page.Items);
        Assert.All(page.Items, transaction => Assert.Equal("completed", transaction.Status));

        var amounts = page.Items.Select(transaction => transaction.Amount).ToArray();
        Assert.Equal(amounts.OrderByDescending(amount => amount), amounts);
    }

    [Fact]
    public async Task Query_and_the_equivalent_get_return_the_same_page()
    {
        var filter = new TransactionFilter
        {
            Name = "acme",
            Statuses = ["pending", "refunded"],
            Sort = "-amount",
            Page = 2,
            PageSize = 3
        };

        using var client = CreateClient();

        using var queryRequest = CreateQueryRequest("/api/transactions", filter);
        using var queryResponse = await client.SendAsync(queryRequest);
        queryResponse.EnsureSuccessStatusCode();
        var viaQuery = await queryResponse.Content.ReadFromJsonAsync<PagedResult<Transaction>>();

        var viaGet = await client.GetFromJsonAsync<PagedResult<Transaction>>(
            "/api/transactions?name=acme&statuses=pending&statuses=refunded&sort=-amount&page=2&pageSize=3");

        Assert.NotNull(viaQuery);
        Assert.NotNull(viaGet);
        Assert.Equal(viaGet!.TotalCount, viaQuery!.TotalCount);
        Assert.Equal(viaGet.Items.Select(transaction => transaction.Id), viaQuery.Items.Select(transaction => transaction.Id));
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task Minimal_api_endpoint_only_accepts_query(string method)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/minimal/transactions");

        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new TransactionFilter());
        }

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Contains("QUERY", response.Content.Headers.Allow);
    }

    [Fact]
    public async Task Post_on_the_controller_is_rejected_and_advertises_query()
    {
        using var client = CreateClient();
        using var content = JsonContent.Create(new TransactionFilter());
        using var response = await client.PostAsync("/api/transactions", content);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Contains("QUERY", response.Content.Headers.Allow);
        Assert.Contains("GET", response.Content.Headers.Allow);
    }

    [Fact]
    public async Task OpenApi_document_describes_query_operations()
    {
        using var client = CreateClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));

        var root = document.RootElement;
        Assert.Equal("3.2.0", root.GetProperty("openapi").GetString());

        var paths = root.GetProperty("paths");

        var controllerOperation = paths.GetProperty("/api/transactions").GetProperty("query");
        Assert.True(controllerOperation.TryGetProperty("requestBody", out _));

        Assert.True(paths.GetProperty("/api/minimal/transactions").TryGetProperty("query", out _));
    }
}
