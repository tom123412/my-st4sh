namespace MyStash.CoreApi.Features.Transactions.V1;

/// <summary>Represents a transaction returned by the API.</summary>
internal sealed record TransactionResponse
{
    public int Id { get; init; }
    public DateOnly Date { get; init; }
    public decimal Amount { get; init; }
    public bool IsExempt { get; init; }
    public decimal Balance { get; init; }
    public required string CategoryName { get; init; }
    public required string CategoryTypeName { get; init; }
    public int AccountId { get; init; }
}
