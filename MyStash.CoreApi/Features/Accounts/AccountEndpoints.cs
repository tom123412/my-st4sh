using System.Security.Claims;
using Asp.Versioning;
using Microsoft.AspNetCore.OData;
using MyStash.CoreApi.Extensions;

namespace MyStash.CoreApi.Features.Accounts;

internal static class AccountEndpoints
{
    extension(WebApplication app)
    {
        public WebApplication MapAccounts()
        {
            var versionSet = app.NewApiVersionSet()
                .HasApiVersion(new ApiVersion(1, 0))
                .ReportApiVersions()
                .Build();

            app.MapODataMetadata("api/core/odata/Accounts/$metadata", AccountODataModel.GetModel())
                .WithApiVersionSet(versionSet)
                .MapToApiVersion(new ApiVersion(1, 0))
                .WithSummary("Get OData metadata");

            app.MapGet("/api/core/odata/Accounts", (
                HttpContext httpContext,
                IAccountService accountService,
                ClaimsPrincipal user) =>
            {
                return accountService.GetAll(GetEmailAddress(user, httpContext.Audience)!);
            })
            .RequireAuthorization(policy => policy.RequireAssertion(context =>
                !string.IsNullOrWhiteSpace(GetEmailAddress(
                    context.User,
                    (context.Resource as HttpContext)!.Audience))))
            .WithApiVersionSet(versionSet)
            .MapToApiVersion(new ApiVersion(1, 0))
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
            .Produces(StatusCodes.Status403Forbidden);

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
