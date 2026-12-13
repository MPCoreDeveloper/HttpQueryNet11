namespace HttpQueryNet11.Api.Contracts;

public sealed record Transaction(
    Guid Id,
    string Name,
    string Status,
    decimal Amount,
    string Currency,
    DateOnly Date);
