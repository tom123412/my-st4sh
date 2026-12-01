namespace MyStash.CoreApi.Features.Transactions;

internal sealed class CategoryType
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

internal sealed class Category
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public bool IsActive { get; set; }

    public int CategoryTypeId { get; set; }
}

internal sealed class Transaction
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public bool IsExempt { get; set; }
    public int CategoryId { get; set; }
    public int AccountId { get; set; }
}

internal sealed record TransactionLedgerEntry(int Id, DateOnly Date, decimal Amount, bool IsExempt, int CategoryId, int AccountId, decimal Balance);