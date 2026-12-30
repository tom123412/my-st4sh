namespace MyStash.CoreApi.Features.Securities;

internal interface ISecurityService
{
    IQueryable<SecurityResponse> GetAll(string emailAddress);
}
