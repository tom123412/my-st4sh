using System.Security.Claims;
using Asp.Versioning.Builder;
using Microsoft.AspNetCore.OData;
using MyStash.CoreApi.Extensions;

namespace MyStash.CoreApi.Features.Accounts;

internal static class AccountEndpoints
{
    extension(WebApplication app)
    {
        public WebApplication MapAccounts()
        {
            var builder = app.NewVersionedApi("Accounts");
            app.MapAccountsV1(builder);

            return app;
        }

        private WebApplication MapAccountsV1(IVersionedEndpointRouteBuilder builder)
        {
            var group = builder
                .MapGroup("/api/core/odata/Accounts")
                .HasApiVersion(1.0)                
                .RequireAuthorization(policy => policy.RequireAssertion(context =>
                    !string.IsNullOrWhiteSpace(GetEmailAddress(context.User, (context.Resource as HttpContext)!.Audience))))
                ;

            group.MapODataMetadata("$metadata", AccountODataModel.GetModel())
                .WithSummary("Get OData metadata")
                .AllowAnonymous()
                ;

            group.MapGet("", (
                HttpContext httpContext,
                IAccountService accountService,
                ClaimsPrincipal user) =>
            {
                return accountService.GetAll(GetEmailAddress(user, httpContext.Audience)!);
            })
            .AddODataQueryEndpointFilter(_ => { }, _ => { })
            .WithODataOptions(options => options
                .Select()
                .Filter()
                .OrderBy()
                .Count()
                .SetMaxTop(100))
            .WithODataResult()
            .WithName("GetAccountsOData")
            .WithSummary("Query accounts with OData")
            .WithDescription("Queries accounts linked to the authenticated user's email.")
            .Produces<IQueryable<AccountResponse>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status403Forbidden)
            ;

            return app;
        }
    }

    private static string? GetEmailAddress(ClaimsPrincipal user, string audience)
    {
        var claimTypesEmail = user.FindFirst(ClaimTypes.Email)?.Value;
        return string.IsNullOrWhiteSpace(claimTypesEmail)
            ? user.FindFirst($"{audience}claims/email")?.Value
            : claimTypesEmail;
    }
}
