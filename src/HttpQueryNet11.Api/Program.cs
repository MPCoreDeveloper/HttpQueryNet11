using HttpQueryNet11.Api.Contracts;
using HttpQueryNet11.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddSingleton<ITransactionStore, InMemoryTransactionStore>();

var app = builder.Build();

app.MapOpenApi();
app.MapControllers();

// Minimal APIs have no MapQuery(...) in .NET 11 either, but MapMethods + HttpMethods.Query work today.
app.MapMethods("/api/minimal/transactions", [HttpMethods.Query],
        (TransactionFilter filter, ITransactionStore store) => Results.Ok(store.Search(filter)))
    .WithName("QueryTransactionsMinimalApi")
    .WithSummary("Search transactions with the HTTP QUERY method (minimal API)")
    .Produces<PagedResult<Transaction>>();

app.MapGet("/", () => Results.Ok(new
{
    service = "HttpQueryNet11",
    method = "QUERY (RFC 10008)",
    rfc = "https://www.rfc-editor.org/rfc/rfc10008.html",
    endpoints = new
    {
        controller = "QUERY /api/transactions",
        controllerGetEquivalent = "GET /api/transactions?name=acme&statuses=pending&page=1&pageSize=5",
        minimalApi = "QUERY /api/minimal/transactions",
        openApi = "GET /openapi/v1.json"
    }
}));

app.Run();

/// <summary>Entry point marker so <c>WebApplicationFactory&lt;Program&gt;</c> can boot the app in tests.</summary>
public partial class Program;

