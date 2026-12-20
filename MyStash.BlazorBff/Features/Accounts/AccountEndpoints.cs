using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using MyStash.BlazorBff.Features.Transactions;

namespace MyStash.BlazorBff.Features.Accounts;

internal static class AccountEndpoints
{
    extension(WebApplication app)
    {
        public WebApplication MapAccounts()
        {
            app.MapGet("/api/bff/fragments/accounts", (
                HttpContext httpContext,
                IHttpClientFactory clientFactory) =>
                GetAccountListFragmentAsync(httpContext, clientFactory));

            app.MapGet("/api/bff/fragments/account-summary", (
                HttpContext httpContext,
                IHttpClientFactory clientFactory) =>
                GetAccountSummaryFragmentAsync(httpContext, clientFactory));

            app.MapGet("/api/bff/fragments/annual-cash-flow", (
                HttpContext httpContext,
                IHttpClientFactory clientFactory) =>
                GetAnnualCashFlowFragmentAsync(httpContext, clientFactory));

            return app;
        }
    }

    private static Task<IResult> GetAccountListFragmentAsync(
        HttpContext httpContext,
        IHttpClientFactory clientFactory) =>
        FetchAccountsFragmentAsync(httpContext, clientFactory, accounts =>
        {
            var requestedAccountId = httpContext.Request.Query["accountId"].ToString();
            var selectedAccountId = int.TryParse(requestedAccountId, out var parsedAccountId)
                && accounts.Any(account => account.Id == parsedAccountId)
                    ? parsedAccountId
                    : accounts.FirstOrDefault()?.Id;

            return new RazorComponentResult<AccountList>(
                new { Accounts = accounts, SelectedAccountId = selectedAccountId });
        });

    private static Task<IResult> GetAccountSummaryFragmentAsync(
        HttpContext httpContext,
        IHttpClientFactory clientFactory) =>
        FetchAccountsFragmentAsync(
            httpContext,
            clientFactory,
            accounts => new RazorComponentResult<AccountSummary>(
                new { Accounts = accounts }));

    private static async Task<IResult> GetAnnualCashFlowFragmentAsync(
        HttpContext httpContext,
        IHttpClientFactory clientFactory)
    {
        var accessToken = await httpContext.GetTokenAsync("access_token");
        var currentYear = DateTime.UtcNow.Year;
        var previousYear = currentYear - 1;
        var startDate = new DateOnly(previousYear, 1, 1);
        var endDate = new DateOnly(currentYear + 1, 1, 1);
        var filter = Uri.EscapeDataString(
            $"Date ge {startDate:yyyy-MM-dd} and Date lt {endDate:yyyy-MM-dd} and IsExempt eq false");
        var client = clientFactory.CreateClient("CoreApiClient");

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/core/odata/Transactions?api-version=1.0&$filter={filter}&$top=10000");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.SendAsync(request, httpContext.RequestAborted);

        if (!response.IsSuccessStatusCode)
        {
            return Results.StatusCode((int)response.StatusCode);
        }

        var feed = await response.Content.ReadFromJsonAsync<TransactionFeed>(
            httpContext.RequestAborted);
        if (feed?.Value is null)
        {
            return Results.Problem(
                "The transactions response was empty or invalid.",
                statusCode: StatusCodes.Status502BadGateway);
        }

        var rows = Enumerable.Range(1, 12)
            .Select(month => new AnnualCashFlowRow(
                new DateOnly(currentYear, month, 1).ToString("MMMM"),
                Sum(feed.Value, month, currentYear, "Debit"),
                Sum(feed.Value, month, previousYear, "Debit"),
                Sum(feed.Value, month, currentYear, "Credit"),
                Sum(feed.Value, month, previousYear, "Credit")))
            .ToList();

        return new RazorComponentResult<AnnualCashFlow>(
            new { Rows = rows, CurrentYear = currentYear, PreviousYear = previousYear });
    }

    private static decimal Sum(
        IEnumerable<TransactionDto> transactions,
        int month,
        int year,
        string categoryTypeName)
    {
        return transactions
            .Where(transaction =>
                transaction.Date.Year == year
                && transaction.Date.Month == month
                && string.Equals(
                    transaction.CategoryTypeName,
                    categoryTypeName,
                    StringComparison.OrdinalIgnoreCase))
            .Sum(transaction => transaction.Amount);
    }

    private static async Task<IResult> FetchAccountsFragmentAsync(
        HttpContext httpContext,
        IHttpClientFactory clientFactory,
        Func<List<AccountDto>, IResult> render)
    {
        var accessToken = await httpContext.GetTokenAsync("access_token");
        var filter = Uri.EscapeDataString("IsActive eq true");
        var client = clientFactory.CreateClient("CoreApiClient");

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/core/odata/Accounts?api-version=1.0&$filter={filter}&$orderby=Name");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.SendAsync(request, httpContext.RequestAborted);

        if (!response.IsSuccessStatusCode)
        {
            return Results.StatusCode((int)response.StatusCode);
        }

        var feed = await response.Content.ReadFromJsonAsync<AccountFeed>(
            httpContext.RequestAborted);
        if (feed?.Value is null)
        {
            return Results.Problem(
                "The accounts response was empty or invalid.",
                statusCode: StatusCodes.Status502BadGateway);
        }

        return render(feed.Value);
    }
}

internal sealed record AccountFeed(List<AccountDto>? Value);

internal sealed record TransactionFeed(List<TransactionDto>? Value);

public sealed record AccountDto(
    int Id,
    string Name,
    bool IsActive,
    decimal Balance);

public sealed record AnnualCashFlowRow(
    string Month,
    decimal CurrentYearDebits,
    decimal PreviousYearDebits,
    decimal CurrentYearCredits,
    decimal PreviousYearCredits);
