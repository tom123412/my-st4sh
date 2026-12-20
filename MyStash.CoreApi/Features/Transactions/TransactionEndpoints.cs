using System.Security.Claims;
using Asp.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OData;
using MyStash.CoreApi.Extensions;

namespace MyStash.CoreApi.Features.Transactions;

internal static class TransactionEndpoints
{
    extension(WebApplication app)
    {
        public WebApplication MapTransactions()
        {
            var versionSet = app.NewApiVersionSet()
                .HasApiVersion(new ApiVersion(1, 0))
                .ReportApiVersions()
                .Build();

            app.MapODataMetadata("api/core/odata/Transactions/$metadata", TransactionODataModel.GetModel())
                .WithApiVersionSet(versionSet)
                .MapToApiVersion(new ApiVersion(1, 0))
                .WithSummary("Get OData metadata");

            app.MapGet("/api/core/odata/Transactions", (
                HttpContext httpContext,
                ITransactionService transactionService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                return transactionService.GetAll(
                    GetEmailAddress(user, httpContext.Audience)!,
                    cancellationToken);
            })
            .RequireAuthorization(policy => policy.RequireAssertion(context =>
                !string.IsNullOrWhiteSpace(GetEmailAddress(context.User, (context.Resource as HttpContext)!.Audience))))
            .WithApiVersionSet(versionSet)
            .MapToApiVersion(new ApiVersion(1, 0))
            .AddODataQueryEndpointFilter(_ => { }, _ => { })
            .WithODataOptions(options => options
                .Select()
                .Filter()
                .OrderBy()
                .Count()
                .SetMaxTop(10000))
            .WithODataResult()
            .WithName("GetTransactionsOData")
            .WithSummary("Query transactions with OData")
            .WithDescription("Queries transactions from accounts linked to the authenticated user's email.")
            .Produces<IQueryable<TransactionResponse>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status403Forbidden);

            app.MapGet("/api/core/odata/Transactions({id:int})", async Task<Results<
                Ok<TransactionResponse>,
                NotFound>> (
                int id,
                HttpContext httpContext,
                ITransactionService transactionService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                var transaction = await transactionService.GetByIdAsync(
                    id,
                    GetEmailAddress(user, httpContext.Audience)!,
                    cancellationToken);
                return transaction is null
                    ? TypedResults.NotFound()
                    : TypedResults.Ok(transaction);
            })
            .RequireAuthorization(policy => policy.RequireAssertion(context =>
                !string.IsNullOrWhiteSpace(GetEmailAddress(context.User, (context.Resource as HttpContext)!.Audience))))
            .WithApiVersionSet(versionSet)
            .MapToApiVersion(new ApiVersion(1, 0))
            .WithName("GetTransactionOData")
            .WithSummary("Get a transaction by ID")
            .WithDescription("Returns a transaction only if its account is linked to the authenticated user's email.")
            .Produces<TransactionResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status403Forbidden);

            app.MapDelete("/api/core/odata/Transactions({id:int})", async Task<Results<
                NoContent,
                NotFound>> (
                int id,
                HttpContext httpContext,
                ITransactionService transactionService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                var deleted = await transactionService.DeleteAsync(
                    id,
                    GetEmailAddress(user, httpContext.Audience)!,
                    cancellationToken);
                return deleted
                    ? TypedResults.NoContent()
                    : TypedResults.NotFound();
            })
            .RequireAuthorization(policy => policy.RequireAssertion(context =>
                !string.IsNullOrWhiteSpace(GetEmailAddress(context.User, (context.Resource as HttpContext)!.Audience))))
            .WithApiVersionSet(versionSet)
            .MapToApiVersion(new ApiVersion(1, 0))
            .WithName("DeleteTransactionOData")
            .WithSummary("Delete a transaction")
            .WithDescription("Deletes a transaction only if its account is linked to the authenticated user's email.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status403Forbidden);

            app.MapPost("/api/core/odata/Transactions", async Task<Results<
                Created<TransactionResponse>,
                NotFound>> (
                CreateTransactionRequest request,
                HttpContext httpContext,
                ITransactionService transactionService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                var transaction = await transactionService.CreateAsync(
                    request,
                    GetEmailAddress(user, httpContext.Audience)!,
                    cancellationToken);
                return transaction is null
                    ? TypedResults.NotFound()
                    : TypedResults.Created(
                        $"/api/core/odata/Transactions({transaction.Id})",
                        transaction);
            })
            .RequireAuthorization(policy => policy.RequireAssertion(context =>
                !string.IsNullOrWhiteSpace(GetEmailAddress(context.User, (context.Resource as HttpContext)!.Audience))))
            .WithApiVersionSet(versionSet)
            .MapToApiVersion(new ApiVersion(1, 0))
            .WithName("CreateTransactionOData")
            .WithSummary("Create a transaction")
            .WithDescription("Creates a transaction for an active category and an account linked to the authenticated user's email.")
            .Produces<TransactionResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound)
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
