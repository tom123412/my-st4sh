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
            app.MapGet("/api/bff/fragments/accounts", async (HttpContext httpContext, IHttpClientFactory clientFactory) =>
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

                var requestedAccountId = httpContext.Request.Query["accountId"].ToString();
                var selectedAccountId = int.TryParse(requestedAccountId, out var parsedAccountId)
                    && feed.Value.Any(account => account.Id == parsedAccountId)
                        ? parsedAccountId
                        : feed.Value.FirstOrDefault()?.Id;

                return new RazorComponentResult<AccountList>(
                    new { Accounts = feed.Value, SelectedAccountId = selectedAccountId });
            });

            return app;
        }
    }
}

internal sealed record AccountFeed(List<AccountDto>? Value);

public sealed record AccountDto(
    int Id,
    string Name,
    bool IsActive);
