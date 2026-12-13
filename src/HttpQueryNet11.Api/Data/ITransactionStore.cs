using HttpQueryNet11.Api.Contracts;

namespace HttpQueryNet11.Api.Data;

public interface ITransactionStore
{
    PagedResult<Transaction> Search(TransactionFilter filter);
}
