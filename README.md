# HttpQueryNet11

[![CI](https://github.com/MPCoreDeveloper/HttpQueryNet11/actions/workflows/ci.yml/badge.svg)](https://github.com/MPCoreDeveloper/HttpQueryNet11/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-11.0-512BD4)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

> **HTTP `QUERY` (RFC 10008) for ASP.NET Core on .NET 11 — including the `[HttpQuery]` attribute the framework does not ship (yet).**

A runnable, tested reference API that answers one question: *can I do a read-only search with a JSON request body today, without abusing POST?*

**Short answer: yes.** `QUERY` is a real HTTP method (Standards Track, June 2026) and .NET 11 already has the plumbing. The only thing missing is the convenience layer — and that is about six lines of code, which is what this repository contains.

---

## TL;DR

- `QUERY` is safe and idempotent like `GET`, but carries a request body like `POST`. It is defined in [RFC 10008](https://www.rfc-editor.org/rfc/rfc10008.html).
- .NET 11 supports it end-to-end at the framework level: `HttpMethods.Query`, Kestrel, routing (`405` + `Allow: QUERY`), model binding and OpenAPI 3.2.
- .NET 11 does **not** ship `[HttpQuery]`, `MapQuery(...)`, a concrete `[HttpMethod("QUERY")]`, or `HttpClient.QueryAsync`.
- The built-in versions are already proposed: [dotnet/aspnetcore#68331](https://github.com/dotnet/aspnetcore/issues/68331) (milestone **.NET 12 planning**), split out of the approved [dotnet/aspnetcore#61089](https://github.com/dotnet/aspnetcore/issues/61089).
- Until then: this repo's `HttpQueryAttribute` is a drop-in `[HttpGet]`-style replacement, verified by integration tests on SDK **11.0.101** / ref pack **11.0.1**.

---

## Why not just GET or POST?

| | `GET /transactions?...` | `QUERY /transactions` + JSON body | `POST /transactions/search` |
|---|---|---|---|
| Read-only semantics | ✅ | ✅ | ⚠️ no guarantee |
| Retry / auto-repeat safe | ✅ | ✅ | ⚠️ only by convention |
| Complex filters (arrays, nested objects) | ❌ URL length, escaping | ✅ | ✅ |
| Body support in browsers (`fetch`) | ❌ `TypeError: Request with GET/HEAD method cannot have body` | ✅ | ✅ |
| Body support in proxies/CDNs | ❌ routinely dropped | ⚠️ depends on infrastructure | ✅ |
| Linkable / bookmarkable | ✅ | ❌ (no body in a link) | ❌ |
| Cacheable by shared caches | ✅ | ⚠️ possible, but the cache key must include the body | ❌ |

Why a `GET` body is not the answer: [RFC 9110 §9.3.1](https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.1) states that content in a `GET` request has no generally defined semantics, so an intermediary is free to reject or ignore it — and browsers refuse to send it at all.

Why `POST` for a read is not ideal: you lose the safety/idempotency signal that clients, retries, gateways and observability tooling can act on. It works (Elasticsearch built an empire on it), but it is a workaround, not a design.

---

## What .NET 11 actually ships

Verified against the `Microsoft.AspNetCore.App.Ref` **11.0.1** reference assemblies:

| Capability | .NET 11 |
|---|---|
| `HttpMethods.Query` / `HttpMethods.IsQuery(string)` | ✅ |
| Kestrel accepts the method | ✅ |
| Routing matches `QUERY`, emits `405` + `Allow: QUERY` | ✅ |
| Body binding (`[FromBody]`, implicit with `[ApiController]`) | ✅ |
| OpenAPI document (`"openapi": "3.2.0"`, `"query"` operation incl. `requestBody`) | ✅ |
| `[HttpQuery]` attribute | ❌ |
| `MapQuery(pattern, handler)` | ❌ |
| Concrete `[HttpMethod("QUERY")]` in MVC | ❌ (only the **abstract** `Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute`) |
| `HttpClient.QueryAsync(...)` | ❌ ([dotnet/runtime#113522](https://github.com/dotnet/runtime/issues/113522), not approved yet) |
| `Accept-Query` response-header helper (RFC 10008 §3) | ❌ |

Two practical papercuts confirm the gap:

1. `[HttpMethod("QUERY")]` does not compile — `HttpMethod` binds to `System.Net.Http.HttpMethod` (**CS0616**), and `HttpMethodAttribute` is abstract (**CS0653**).
2. Inside a subclass of `HttpMethodAttribute`, the name `HttpMethods` binds to the inherited property, not the static class (**CS0236**) — hence the fully-qualified reference in `HttpQueryAttribute.cs`.

## Quick start

```bash
git clone https://github.com/MPCoreDeveloper/HttpQueryNet11.git
cd HttpQueryNet11
dotnet run --project src/HttpQueryNet11.Api
# -> Now listening on: http://localhost:5172
```

### Send a QUERY request

```bash
curl -i -X QUERY http://localhost:5172/api/transactions \
  -H "Content-Type: application/json" \
  -d '{"name":"acme","statuses":["completed","refunded"],"from":"2026-02-01","sort":"-amount","page":1,"pageSize":3}'
```

Real response from this repository:

```http
HTTP/1.1 200 OK
Content-Type: application/json; charset=utf-8

{"items":[
  {"id":"00000000-0000-0000-0000-000000000021","name":"Acme Corp","status":"completed","amount":210.0,"currency":"EUR","date":"2026-04-16"},
  {"id":"00000000-0000-0000-0000-000000000015","name":"Acme Corp","status":"refunded","amount":163.5,"currency":"EUR","date":"2026-03-17"},
  {"id":"00000000-0000-0000-0000-000000000009","name":"Acme Corp","status":"completed","amount":117.0,"currency":"EUR","date":"2026-02-15"}
],"page":1,"pageSize":3,"totalCount":3,"totalPages":1}
```

> **Windows / PowerShell:** quoted JSON inside `-d` is painful. Write the body to a file and use `--data-binary "@payload.json"`:
>
> ```powershell
> '{"name":"acme","statuses":["completed"],"pageSize":3}' | Set-Content payload.json -Encoding utf8
> curl.exe -i -X QUERY http://localhost:5172/api/transactions -H "Content-Type: application/json" --data-binary "@payload.json"
> ```

Nothing else is needed: no `AddControllers` tricks, no middleware, no custom routing. `QUERY` is just an HTTP method that routing understands.

---

## The missing attribute

`src/HttpQueryNet11.Api/Routing/HttpQueryAttribute.cs` — the whole thing:

```csharp
using Microsoft.AspNetCore.Mvc.Routing;

namespace HttpQueryNet11.Api.Routing;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class HttpQueryAttribute : HttpMethodAttribute
{
    // Note: "HttpMethods" alone would bind to the inherited HttpMethodAttribute.HttpMethods
    // property, so the static class is referenced with its full name here.
    private static readonly string[] QueryMethod = [Microsoft.AspNetCore.Http.HttpMethods.Query];

    public HttpQueryAttribute()
        : base(QueryMethod)
    {
    }

    public HttpQueryAttribute(string template)
        : base(QueryMethod, template)
    {
    }
}
```

That is the entire missing feature. When [dotnet/aspnetcore#68331](https://github.com/dotnet/aspnetcore/issues/68331) ships, delete this file and add `using Microsoft.AspNetCore.Mvc;`.

### Use it like `[HttpGet]`

```csharp
[ApiController]
[Route("api/transactions")]
public sealed class TransactionsController(ITransactionStore store) : ControllerBase
{
    [HttpQuery]                                  // body inferred from [ApiController]; [FromBody] also works
    public ActionResult<PagedResult<Transaction>> Search([FromBody] TransactionFilter filter)
        => Ok(store.Search(filter));
}
```

Everything behaves like the built-in verb attributes:

- route templates work: `[HttpQuery("v2")]`
- `[FromBody]`, validation attributes and `[ProducesResponseType]` work
- `ApiExplorer` / OpenAPI picks it up
- requests with another method get `405` with a correct `Allow` header

## Minimal APIs

There is no `MapQuery(...)` in .NET 11, but you do not need one:

```csharp
app.MapMethods("/api/minimal/transactions", [HttpMethods.Query],
        (TransactionFilter filter, ITransactionStore store) => Results.Ok(store.Search(filter)))
    .WithName("QueryTransactionsMinimalApi")
    .Produces<PagedResult<Transaction>>();
```

`HttpMethods.Query` exists in .NET 11, so no magic strings are required.

---

## Calling it from a client

`HttpClient.QueryAsync(...)` does not exist yet ([dotnet/runtime#113522](https://github.com/dotnet/runtime/issues/113522)), but `HttpRequestMessage` handles it fine:

```csharp
using var request = new HttpRequestMessage(new HttpMethod("QUERY"), "/api/transactions")
{
    Content = JsonContent.Create(new
    {
        name = "acme",
        statuses = new[] { "completed", "refunded" },
        sort = "-amount",
        page = 1,
        pageSize = 3
    })
};

using var response = await httpClient.SendAsync(request);
response.EnsureSuccessStatusCode();

var page = await response.Content.ReadFromJsonAsync<PagedResult<Transaction>>();
```

Browsers accept it too — `fetch` allows any method except `CONNECT`/`TRACE`/`TRACK`:

```js
const response = await fetch('/api/transactions', {
  method: 'QUERY',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ name: 'acme', statuses: ['completed'], pageSize: 3 })
});
```

Note that a cross-origin `QUERY` triggers a CORS preflight: configure your policy for it like any other non-simple method.

---

## Verified behaviour

`dotnet test` on SDK 11.0.101:

```
Passed!  - Failed: 0, Passed: 8, Skipped: 0, Total: 8
```

| Test | What it proves |
|---|---|
| `Query_binds_the_body_and_applies_the_filter` | JSON body binds, filters/sorting/paging are applied, `Request.Method == "QUERY"` |
| `Query_and_the_equivalent_get_return_the_same_page` | `QUERY` + body is equivalent to `GET` + query string |
| `Minimal_api_endpoint_only_accepts_query` (×4 methods) | `MapMethods(..., [HttpMethods.Query])` rejects `GET`/`POST`/`PUT`/`DELETE` with `405` |
| `Post_on_the_controller_is_rejected_and_advertises_query` | `405` + `Allow: GET, QUERY` |
| `OpenApi_document_describes_query_operations` | document is **OpenAPI 3.2.0** and contains `query` operations with a `requestBody` |

Observed headers:

```http
# GET /api/minimal/transactions   (endpoint only supports QUERY)
HTTP/1.1 405 Method Not Allowed
Allow: QUERY

# POST /api/transactions          (controller has GET + QUERY)
HTTP/1.1 405 Method Not Allowed
Allow: GET, QUERY
```

Observed OpenAPI fragment:

```json
{
  "openapi": "3.2.0",
  "paths": {
    "/api/transactions": {
      "query": {
        "requestBody": {
          "content": { "application/json": { "schema": { "$ref": "#/components/schemas/TransactionFilter" } } },
          "required": true
        },
        "responses": { "200": { "description": "OK" } }
      }
    }
  }
}
```

Because the document is 3.2, OpenAPI-aware client/server generators already understand the operation.

## Caveats before you ship

`QUERY` is standardised and the server side works, but it is not a drop-in replacement for every read endpoint yet.

1. **Caching is not free.** [RFC 10008 §2.7](https://www.rfc-editor.org/rfc/rfc10008.html#section-2.7) says responses *are* cacheable, but the cache key **MUST** incorporate the request content and related metadata — a cache has to read the whole body to compute the key, which is "inherently more complex than caching responses to GET". Most CDNs and browser caches do not implement this today.
2. **Offer a GET equivalent.** [RFC 10008 §2.2](https://www.rfc-editor.org/rfc/rfc10008.html#section-2.2) defines the *equivalent resource*: a GET-able resource derived from the QUERY request. Return a `Location`/`Content-Location` for it and clients can switch to plain `GET` for caching and linkability. This repo's `GET /api/transactions?...` action is exactly that.
3. **Intermediaries may not know the method.** API gateways, WAFs, reverse proxies and some hosting front doors reject unknown methods (`405`/`501`). Test your full chain before you move a public endpoint off `POST`.
4. **Client tooling lags.** `HttpClient.QueryAsync` is not in .NET 11, and not every code generator, HTTP client UI or debugger handles a custom method yet. `HttpRequestMessage`/`fetch` are the reliable paths.
5. **Framework edge cases are still being closed.** .NET 11 Preview 6's CSRF middleware treated `QUERY` as unsafe ([#67825](https://github.com/dotnet/aspnetcore/issues/67825), fixed by [#67839](https://github.com/dotnet/aspnetcore/pull/67839)); metrics/tracing naming for the method is tracked in [#63276](https://github.com/dotnet/aspnetcore/issues/63276). Verify the specifics on the exact build you deploy.
6. **Keep the semantics honest.** `QUERY` is safe and idempotent: never use it for anything that mutates state, or clients and retry logic will get hurt by the exact guarantee that makes it attractive.
7. **CORS.** A cross-origin `QUERY` is a non-simple request and will be preflighted.

---

## Status of first-class support

| Item | Where it stands |
|---|---|
| Core QUERY support (routing, `HttpMethods.Query`, Kestrel) | Shipped, tracked and closed in [#61089](https://github.com/dotnet/aspnetcore/issues/61089) (`api-approved`) |
| `HttpQueryAttribute` + `MapQuery` | Proposed in [#68331](https://github.com/dotnet/aspnetcore/issues/68331) — **milestone: .NET 12 planning**, `api-ready-for-review` |
| `HttpClient.QueryAsync` | Proposed in [dotnet/runtime#113522](https://github.com/dotnet/runtime/issues/113522) |
| OpenAPI 3.2 (`query` operations) | Already shipping in ASP.NET Core 11 |
| CSRF middleware treats QUERY as safe | Fixed during .NET 11 ([#67839](https://github.com/dotnet/aspnetcore/pull/67839)) |

If you want the attribute in the box, 👍 or comment on #68331 — that is the cheapest way to influence the milestone.

---

## Repository layout

```
HttpQueryNet11/
├── src/HttpQueryNet11.Api/
│   ├── Contracts/            TransactionFilter, Transaction, PagedResult<T>
│   ├── Controllers/          TransactionsController ([HttpQuery] + GET equivalent)
│   ├── Data/                 InMemoryTransactionStore (deterministic sample data)
│   ├── Routing/              HttpQueryAttribute  <-- the missing piece
│   └── Program.cs            controllers + minimal API + OpenAPI
├── tests/HttpQueryNet11.Tests/
│   └── HttpQueryTests.cs     8 integration tests (WebApplicationFactory)
├── .github/workflows/ci.yml  build + test on .NET 11
└── global.json               SDK 11.0.100, rollForward latestFeature
```

## Build & test

```bash
dotnet build
dotnet test
dotnet run --project src/HttpQueryNet11.Api
```

The test suite boots the real pipeline with `WebApplicationFactory<Program>`; no external services are required. CI runs the same commands on `ubuntu-latest` with the .NET 11 SDK.

## References

- [RFC 10008 — The HTTP QUERY Method](https://www.rfc-editor.org/rfc/rfc10008.html) (Standards Track, June 2026)
- [RFC 9110 §9.3.1 — GET](https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.1) (why a GET body has no defined semantics)
- [RFC 9111 — HTTP Caching](https://www.rfc-editor.org/rfc/rfc9111.html)
- [dotnet/aspnetcore#61089 — Support the new QUERY HTTP method](https://github.com/dotnet/aspnetcore/issues/61089)
- [dotnet/aspnetcore#68331 — Add Map and Attribute for QUERY HTTP verb](https://github.com/dotnet/aspnetcore/issues/68331)
- [dotnet/runtime#113522 — HttpClient.QueryAsync](https://github.com/dotnet/runtime/issues/113522)

## License

[MIT](LICENSE). Not affiliated with or endorsed by Microsoft. The sample store is in-memory and resets on every start.



