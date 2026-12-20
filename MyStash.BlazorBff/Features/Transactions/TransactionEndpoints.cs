using System.Net.Http.Headers;
using System.Globalization;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MyStash.BlazorBff.Features.Transactions;

internal static class TransactionEndpoints
{
    extension(WebApplication app)
    {
        public WebApplication MapTransactions()
        {
            app.MapPost("/api/bff/fragments/transactions", async (
                HttpContext httpContext,
                IFormCollection form,
                IHttpClientFactory clientFactory) =>
            {
                var accessToken = await httpContext.GetTokenAsync("access_token");
                var accountIdText = form["accountId"].ToString();
                var dateText = form["date"].ToString();
                var amountText = form["amount"].ToString();
                var categoryTypeName = form["categoryTypeName"].ToString();

                if (!int.TryParse(accountIdText, out var accountId)
                    || !DateOnly.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                    || !decimal.TryParse(amountText, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
                    || categoryTypeName is not ("Debit" or "Credit"))
                {
                    return Results.BadRequest("Enter a valid date, amount, account, and transaction type.");
                }

                var payload = new CreateTransactionDto(
                    date,
                    amount,
                    form["isExempt"].ToString().Equals("true", StringComparison.OrdinalIgnoreCase),
                    accountId,
                    categoryTypeName);

                var client = clientFactory.CreateClient("CoreApiClient");
                using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/core/odata/Transactions?api-version=1.0")
                {
                    Content = JsonContent.Create(payload)
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                using var response = await client.SendAsync(request, httpContext.RequestAborted);

                if (!response.IsSuccessStatusCode)
                {
                    return Results.StatusCode((int)response.StatusCode);
                }

                var createdTransaction = await response.Content.ReadFromJsonAsync<TransactionDto>(
                    httpContext.RequestAborted);
                if (createdTransaction is null)
                {
                    return Results.Problem(
                        "The created transaction response was empty or invalid.",
                        statusCode: StatusCodes.Status502BadGateway);
                }

                return await GetTransactionsAsync(
                    client,
                    accessToken,
                    accountId.ToString(CultureInfo.InvariantCulture),
                    httpContext.RequestAborted,
                    createdTransaction.Id);
            });

            app.MapGet("/api/bff/fragments/transactions", async (HttpContext httpContext, IHttpClientFactory clientFactory) =>
            {
                var accessToken = await httpContext.GetTokenAsync("access_token");
                var accountId = httpContext.Request.Query["accountId"].ToString();
                var client = clientFactory.CreateClient("CoreApiClient");

                return await GetTransactionsAsync(
                    client,
                    accessToken,
                    accountId,
                    httpContext.RequestAborted);
            });

            app.MapDelete("/api/bff/fragments/transactions/{id:int}", async (
                int id,
                HttpContext httpContext,
                IHttpClientFactory clientFactory) =>
            {
                var accessToken = await httpContext.GetTokenAsync("access_token");
                var accountId = httpContext.Request.Query["accountId"].ToString();
                var client = clientFactory.CreateClient("CoreApiClient");

                using var request = new HttpRequestMessage(
                    HttpMethod.Delete,
                    $"/api/core/odata/Transactions({id})?api-version=1.0");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                using var response = await client.SendAsync(request, httpContext.RequestAborted);

                if (!response.IsSuccessStatusCode)
                {
                    return Results.StatusCode((int)response.StatusCode);
                }

                return await GetTransactionsAsync(
                    client,
                    accessToken,
                    accountId,
                    httpContext.RequestAborted);
            });

            return app;
        }
    }

    private static async Task<IResult> GetTransactionsAsync(
        HttpClient client,
        string? accessToken,
        string accountId,
        CancellationToken cancellationToken,
        int? highlightedTransactionId = null)
    {
        var sixMonthsAgo = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-6);
        var filters = new List<string>
        {
            $"Date ge {sixMonthsAgo:yyyy-MM-dd}"
        };
        if (int.TryParse(accountId, out var parsedAccountId))
        {
            filters.Add($"AccountId eq {parsedAccountId}");
        }

        var filter = Uri.EscapeDataString(string.Join(" and ", filters));
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/core/odata/Transactions?api-version=1.0&$filter={filter}&$orderby=Date%20desc,Id%20desc");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return Results.StatusCode((int)response.StatusCode);
        }

        var feed = await response.Content.ReadFromJsonAsync<ODataFeed<TransactionDto>>(
            cancellationToken);
        if (feed?.Value is null)
        {
            return Results.Problem(
                "The transactions response was empty or invalid.",
                statusCode: StatusCodes.Status502BadGateway);
        }

        return new RazorComponentResult<TransactionList>(
            new
            {
                Transactions = feed.Value,
                HighlightedTransactionId = highlightedTransactionId
            });
    }
}

internal sealed record ODataFeed<T>(List<T>? Value);

public sealed record TransactionDto(
    int Id,
    DateOnly Date,
    decimal Amount,
    bool IsExempt,
    decimal Balance,
    string CategoryTypeName,
    int AccountId);

internal sealed record CreateTransactionDto(
    DateOnly Date,
    decimal Amount,
    bool IsExempt,
    int AccountId,
    string CategoryTypeName);
