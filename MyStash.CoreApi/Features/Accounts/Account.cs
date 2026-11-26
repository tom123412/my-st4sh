namespace MyStash.CoreApi.Features.Accounts;

internal sealed class User
{
    public int Id { get; set; }
}

internal sealed class UserEmail
{
    public int Id { get; set; }
    public required string Email { get; set; }

    public int UserId { get; set; }    
}

internal sealed class Account
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public bool IsActive { get; set; }

    public int UserId { get; set; }    
}