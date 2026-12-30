namespace MyStash.CoreApi.Features.Securities;

/// <summary>Represents a security available to the authenticated user.</summary>
internal sealed record SecurityResponse
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public bool IsActive { get; init; }
}
