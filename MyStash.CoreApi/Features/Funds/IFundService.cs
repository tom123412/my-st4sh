namespace MyStash.CoreApi.Features.Funds;

internal interface IFundService
{
    IQueryable<FundResponse> GetAll(string emailAddress);
}
