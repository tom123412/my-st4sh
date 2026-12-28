using System.Security.Claims;
using Asp.Versioning.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OData;
using MyStash.CoreApi.Extensions;
using CreateTransactionRequestV1 = MyStash.CoreApi.Features.Transactions.V1.CreateTransactionRequest;
using CreateTransactionRequestV2 = MyStash.CoreApi.Features.Transactions.V1.CreateTransactionRequest;
using TransactionODataModelV1 = MyStash.CoreApi.Features.Transactions.V1.TransactionODataModel;
using TransactionODataModelV2 = MyStash.CoreApi.Features.Transactions.V1.TransactionODataModel;
using TransactionResponseV1 = MyStash.CoreApi.Features.Transactions.V1.TransactionResponse;
using TransactionResponseV2 = MyStash.CoreApi.Features.Transactions.V1.TransactionResponse;

namespace MyStash.CoreApi.Features.Transactions;

internal static class TransactionEndpoints
{
    extension(WebApplication app)
    {
        public WebApplication MapTransactions()
        {
            var builder = app.NewVersionedApi("Transactions");
            app.MapTransactionsV1(builder);
            app.MapTransactionsV2(builder);

            return app;
        }

        private WebApplication MapTransactionsV1(IVersionedEndpointRouteBuilder builder)
        {
            var group = builder
                .MapGroup("/api/core/odata/Transactions")
                .HasApiVersion(1.0)                
                .RequireAuthorization(policy => policy.RequireAssertion(context =>
                    !string.IsNullOrWhiteSpace(GetEmailAddress(context.User, (context.Resource as HttpContext)!.Audience))))
                ;

            group.MapODataMetadata("$metadata", TransactionODataModelV1.GetModel())
                .WithSummary("Get OData metadata")
                .AllowAnonymous()
                ;

            group.MapGet("", (
                HttpContext httpContext,
                ITransactionService transactionService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                var v2Transactions = transactionService.GetAll(
                    GetEmailAddress(user, httpContext.Audience)!,
                    cancellationToken);

                return v2Transactions.Select(transaction => new TransactionResponseV1
                {
                    Id = transaction.Id,
                    Date = transaction.Date,
                    Amount = transaction.Amount,
                    IsExempt = transaction.IsExempt,
                    Balance = transaction.Balance,
                    CategoryName = transaction.CategoryName,
                    CategoryTypeName = transaction.CategoryTypeName,
                    AccountId = transaction.AccountId
                });
            })
            .AddODataQueryEndpointFilter(_ => { }, _ => { })
            .WithODataOptions(options => options
                .Select()
                .Filter()
                .OrderBy()
                .Count()
                .SetMaxTop(10000))
            .WithODataResult()
            .WithSummary("Query transactions with OData")
            .WithDescription("Queries transactions from accounts linked to the authenticated user's email.")
            .Produces<IQueryable<TransactionResponseV1>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status403Forbidden);

            group.MapGet("({id:int})", async Task<Results<
                Ok<TransactionResponseV1>,
                NotFound>> (
                int id,
                HttpContext httpContext,
                ITransactionService transactionService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                var v2Transaction = await transactionService.GetByIdAsync(
                    id,
                    GetEmailAddress(user, httpContext.Audience)!,
                    cancellationToken);
                return v2Transaction is null
                    ? TypedResults.NotFound()
                    : TypedResults.Ok(v2Transaction);
            })
            .WithSummary("Get a transaction by ID")
            .WithDescription("Returns a transaction only if its account is linked to the authenticated user's email.")
            .Produces<TransactionResponseV1>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status403Forbidden);

            group.MapDelete("({id:int})", async Task<Results<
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
            .WithSummary("Delete a transaction")
            .WithDescription("Deletes a transaction only if its account is linked to the authenticated user's email.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status403Forbidden);

            group.MapPost("", async Task<Results<
                Created<TransactionResponseV1>,
                NotFound>> (
                CreateTransactionRequestV1 request,
                HttpContext httpContext,
                ITransactionService transactionService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                var v2Request = new CreateTransactionRequestV2
                {
                    Date = request.Date,
                    Amount = request.Amount,
                    IsExempt = request.IsExempt,
                    AccountId = request.AccountId,
                    CategoryTypeName = request.CategoryTypeName
                };
                var v2Transaction = await transactionService.CreateAsync(
                    v2Request,
                    GetEmailAddress(user, httpContext.Audience)!,
                    cancellationToken);
                return v2Transaction is null
                    ? TypedResults.NotFound()
                    : TypedResults.Created(
                        $"/api/core/odata/Transactions({v2Transaction.Id})",
                        v2Transaction);
            })
            .WithSummary("Create a transaction")
            .WithDescription("Creates a transaction for an active category and an account linked to the authenticated user's email.")
            .Produces<TransactionResponseV1>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status403Forbidden);

            return app;
        }

        private WebApplication MapTransactionsV2(IVersionedEndpointRouteBuilder builder)
        {
                var group = builder
                .MapGroup("/api/core/odata/Transactions")
                .HasApiVersion(2.0)                
                .RequireAuthorization(policy => policy.RequireAssertion(context =>
                    !string.IsNullOrWhiteSpace(GetEmailAddress(context.User, (context.Resource as HttpContext)!.Audience))))
                ;

            group.MapODataMetadata("$metadata", TransactionODataModelV2.GetModel())
                .WithSummary("Get OData metadata");

            group.MapGet("Transactions", (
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
            .AddODataQueryEndpointFilter(_ => { }, _ => { })
            .WithODataOptions(options => options
                .Select()
                .Filter()
                .OrderBy()
                .Count()
                .SetMaxTop(10000))
            .WithODataResult()
            .WithSummary("Query transactions with OData")
            .WithDescription("Queries transactions from accounts linked to the authenticated user's email.")
            .Produces<IQueryable<TransactionResponseV2>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status403Forbidden);

            group.MapGet("({id:int})", async Task<Results<
                Ok<TransactionResponseV2>,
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
            .WithSummary("Get a transaction by ID")
            .WithDescription("Returns a transaction only if its account is linked to the authenticated user's email.")
            .Produces<TransactionResponseV2>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status403Forbidden);

            group.MapDelete("({id:int})", async Task<Results<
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
            .HasApiVersion(2.0)
            .WithSummary("Delete a transaction")
            .WithDescription("Deletes a transaction only if its account is linked to the authenticated user's email.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status403Forbidden);

            group.MapPost("", async Task<Results<
                Created<TransactionResponseV2>,
                NotFound>> (
                CreateTransactionRequestV2 request,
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
            .WithSummary("Create a transaction")
            .WithDescription("Creates a transaction for an active category and an account linked to the authenticated user's email.")
            .Produces<TransactionResponseV2>(StatusCodes.Status201Created)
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
