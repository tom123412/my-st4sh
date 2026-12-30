using System.Security.Claims;
using Asp.Versioning.Builder;
using Microsoft.AspNetCore.OData;
using MyStash.CoreApi.Extensions;

namespace MyStash.CoreApi.Features.Securities;

internal static class SecurityEndpoints
{
    extension(WebApplication app)
    {
        public WebApplication MapSecurities()
        {
            var builder = app.NewVersionedApi("Securities");
            app.MapSecuritiesV1(builder);

            return app;
        }

        private WebApplication MapSecuritiesV1(IVersionedEndpointRouteBuilder builder)
        {
            var group = builder
                .MapGroup("/api/core/odata/Securities")
                .HasApiVersion(1.0)                
                .RequireAuthorization(policy => policy.RequireAssertion(context =>
                    !string.IsNullOrWhiteSpace(context.User.GetEmailAddress((context.Resource as HttpContext)!.Audience))))
                ;

            group.MapODataMetadata("$metadata", SecurityODataModel.GetModel())
                .WithSummary("Get OData metadata")
                .AllowAnonymous()
                ;

            group.MapGet("", (
                HttpContext httpContext,
                ISecurityService securityService,
                ClaimsPrincipal user) =>
            {
                return securityService.GetAll(user.GetEmailAddress(httpContext.Audience)!);
            })
            .AddODataQueryEndpointFilter(_ => { }, _ => { })
            .WithODataOptions(options => options
                .Select()
                .Filter()
                .OrderBy()
                .Count()
                .SetMaxTop(100))
            .WithODataResult()
            .WithName("GetSecuritiesOData")
            .WithSummary("Query securities with OData")
            .WithDescription("Queries securities linked to the authenticated user's email.")
            .Produces<IQueryable<SecurityResponse>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status403Forbidden)
            ;

            return app;
        }
    }
}
