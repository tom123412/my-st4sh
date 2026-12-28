using System.Security.Claims;
using Asp.Versioning.Builder;
using Microsoft.AspNetCore.OData;
using MyStash.CoreApi.Extensions;

namespace MyStash.CoreApi.Features.Funds;

internal static class FundEndpoints
{
    extension(WebApplication app)
    {
        public WebApplication MapFunds()
        {
            var builder = app.NewVersionedApi("Funds");
            app.MapFundsV1(builder);

            return app;
        }

        private WebApplication MapFundsV1(IVersionedEndpointRouteBuilder builder)
        {
            var group = builder
                .MapGroup("/api/core/odata/Funds")
                .HasApiVersion(1.0)                
                .RequireAuthorization(policy => policy.RequireAssertion(context =>
                    !string.IsNullOrWhiteSpace(GetEmailAddress(context.User, (context.Resource as HttpContext)!.Audience))))
                ;

            group.MapODataMetadata("$metadata", FundODataModel.GetModel())
                .WithSummary("Get OData metadata")
                .AllowAnonymous()
                ;

            group.MapGet("", (
                HttpContext httpContext,
                IFundService fundService,
                ClaimsPrincipal user) =>
            {
                return fundService.GetAll(GetEmailAddress(user, httpContext.Audience)!);
            })
            .AddODataQueryEndpointFilter(_ => { }, _ => { })
            .WithODataOptions(options => options
                .Select()
                .Filter()
                .OrderBy()
                .Count()
                .SetMaxTop(100))
            .WithODataResult()
            .WithName("GetFundsOData")
            .WithSummary("Query funds with OData")
            .WithDescription("Queries funds linked to the authenticated user's email.")
            .Produces<IQueryable<FundResponse>>(StatusCodes.Status200OK)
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
