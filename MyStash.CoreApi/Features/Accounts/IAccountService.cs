namespace MyStash.CoreApi.Features.Accounts;

internal interface IAccountService
{
    IQueryable<AccountResponse> GetAll(string emailAddress);
}
