using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;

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

public sealed record AccountDto(
    int Id,
    string Name,
    bool IsActive,
    decimal Balance);
