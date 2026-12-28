namespace MyStash.CoreApi.Features.Funds;

/// <summary>Represents a fund available to the authenticated user.</summary>
internal sealed record FundResponse
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public bool IsActive { get; init; }
    public decimal Balance { get; init; }
}
