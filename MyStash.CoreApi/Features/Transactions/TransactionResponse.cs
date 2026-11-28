namespace MyStash.CoreApi.Features.Transactions;

/// <summary>Represents a transaction returned by the API.</summary>
internal sealed record TransactionResponse(
    int Id,
    DateOnly Date,
    decimal Amount,
    bool IsExempt,
    decimal Balance,
    string CategoryName,
    string CategoryTypeName,
    int AccountId);
