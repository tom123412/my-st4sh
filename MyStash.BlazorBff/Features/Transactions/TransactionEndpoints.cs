using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MyStash.BlazorBff.Features.Transactions;

internal static class TransactionEndpoints
{
    extension(WebApplication app)
    {
        public WebApplication MapTransactions()
        {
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
        CancellationToken cancellationToken)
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
            $"/api/core/odata/Transactions?api-version=1.0&$filter={filter}&$orderby=Date%20desc");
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
            new { Transactions = feed.Value });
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
