using HttpQueryNet11.Api.Contracts;

namespace HttpQueryNet11.Api.Data;

/// <summary>
/// Deterministic in-memory data so the sample runs (and the tests assert) without a database.
/// </summary>
public sealed class InMemoryTransactionStore : ITransactionStore
{
    private static readonly string[] Statuses = ["pending", "completed", "failed", "refunded"];

    private readonly IReadOnlyList<Transaction> _transactions = Seed();

    public PagedResult<Transaction> Search(TransactionFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var normalized = filter.Normalize();
        IEnumerable<Transaction> query = _transactions;

        if (!string.IsNullOrWhiteSpace(normalized.Name))
        {
            var name = normalized.Name.Trim();
            query = query.Where(t => t.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
        }

        if (normalized.Statuses is { Length: > 0 } statuses)
        {
            query = query.Where(t => statuses.Contains(t.Status, StringComparer.OrdinalIgnoreCase));
        }

        if (normalized.From is { } from)
        {
            query = query.Where(t => t.Date >= from);
        }

        if (normalized.To is { } to)
        {
            query = query.Where(t => t.Date <= to);
        }

        if (normalized.MinAmount is { } minAmount)
        {
            query = query.Where(t => t.Amount >= minAmount);
        }

        var descending = normalized.Sort.StartsWith('-');
        query = (descending ? normalized.Sort[1..] : normalized.Sort).ToLowerInvariant() switch
        {
            "amount" => descending ? query.OrderByDescending(t => t.Amount) : query.OrderBy(t => t.Amount),
            "name" => descending
                ? query.OrderByDescending(t => t.Name, StringComparer.OrdinalIgnoreCase)
                : query.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase),
            "status" => descending
                ? query.OrderByDescending(t => t.Status, StringComparer.OrdinalIgnoreCase)
                : query.OrderBy(t => t.Status, StringComparer.OrdinalIgnoreCase),
            _ => descending ? query.OrderByDescending(t => t.Date) : query.OrderBy(t => t.Date)
        };

        var totalCount = query.Count();
        var items = query
            .Skip((normalized.Page - 1) * normalized.PageSize)
            .Take(normalized.PageSize)
            .ToArray();

        return new PagedResult<Transaction>(items, normalized.Page, normalized.PageSize, totalCount);
    }

    private static IReadOnlyList<Transaction> Seed()
    {
        var start = new DateOnly(2026, 1, 1);

        return Enumerable.Range(1, 24)
            .Select(i => new Transaction(
                Id: Guid.Parse($"00000000-0000-0000-0000-{i:D12}"),
                Name: i % 3 == 0 ? "Acme Corp" : $"Counterparty {i:D2}",
                Status: Statuses[i % Statuses.Length],
                Amount: (10m * i) + ((i % 7) * 13.5m),
                Currency: "EUR",
                Date: start.AddDays(i * 5)))
            .ToArray();
    }
}
