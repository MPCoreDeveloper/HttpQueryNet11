namespace HttpQueryNet11.Api.Contracts;

/// <summary>
/// The kind of payload that is too large for a query string and too read-only for a POST body:
/// free text, an array of statuses, a date range, sorting and paging in one shot.
/// </summary>
public sealed record TransactionFilter
{
    public const int MaxPageSize = 200;

    /// <summary>Case-insensitive match on the counterparty name.</summary>
    public string? Name { get; init; }

    /// <summary>
    /// One or more statuses. An array is exactly the kind of filter a query string cannot express
    /// comfortably (repeated keys, escaping, length limits).
    /// </summary>
    public string[]? Statuses { get; init; }

    /// <summary>Inclusive lower bound on the transaction date.</summary>
    public DateOnly? From { get; init; }

    /// <summary>Inclusive upper bound on the transaction date.</summary>
    public DateOnly? To { get; init; }

    /// <summary>Minimum amount.</summary>
    public decimal? MinAmount { get; init; }

    /// <summary>Field name, optionally prefixed with '-' for descending. Example: <c>-amount</c>.</summary>
    public string Sort { get; init; } = "-date";

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    /// <summary>Clamps paging and cleans up the filter before it reaches the store.</summary>
    public TransactionFilter Normalize() => this with
    {
        Page = Math.Max(1, Page),
        PageSize = Math.Clamp(PageSize, 1, MaxPageSize),
        Statuses = Statuses?
            .Where(status => !string.IsNullOrWhiteSpace(status))
            .Select(status => status.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray(),
        Sort = string.IsNullOrWhiteSpace(Sort) ? "-date" : Sort.Trim()
    };
}
