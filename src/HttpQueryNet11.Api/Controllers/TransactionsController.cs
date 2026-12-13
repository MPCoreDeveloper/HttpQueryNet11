using HttpQueryNet11.Api.Contracts;
using HttpQueryNet11.Api.Data;
using HttpQueryNet11.Api.Routing;
using Microsoft.AspNetCore.Mvc;

namespace HttpQueryNet11.Api.Controllers;

[ApiController]
[Route("api/transactions")]
[Produces("application/json")]
public sealed class TransactionsController(ITransactionStore store) : ControllerBase
{
    /// <summary>
    /// Searches transactions: GET semantics (safe, idempotent), POST payload.
    /// </summary>
    [HttpQuery]
    [ProducesResponseType<PagedResult<Transaction>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<PagedResult<Transaction>> Search([FromBody] TransactionFilter filter)
        => Ok(store.Search(filter));

    /// <summary>
    /// The same search expressed as a classic GET + query string, for comparison.
    /// Use this one when you need linkable, cacheable URLs (see RFC 10008 section 2.2).
    /// </summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<Transaction>>(StatusCodes.Status200OK)]
    public ActionResult<PagedResult<Transaction>> SearchViaQueryString([FromQuery] TransactionFilter filter)
        => Ok(store.Search(filter));
}
