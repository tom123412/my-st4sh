namespace MyStash.CoreApi.Features.Accounts;

/// <summary>Represents an account available to the authenticated user.</summary>
internal sealed record AccountResponse
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public bool IsActive { get; init; }
    public decimal Balance { get; init; }
}
