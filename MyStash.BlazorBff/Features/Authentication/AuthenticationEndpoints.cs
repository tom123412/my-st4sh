using System.Security.Claims;
using Auth0.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MyStash.BlazorBff.Features.Authentication;

internal static class AuthenticationEndpoints
{
    extension(WebApplication app)
    {
        public WebApplication MapAuthentication(string audience)
        {
            app
                .MapGet("/api/bff/login", (string? returnUrl) =>
                {
                    var properties = new LoginAuthenticationPropertiesBuilder()
                        .WithRedirectUri(IsLocalReturnUrl(returnUrl) ? returnUrl! : "/")
                        .Build();
                    return Results.Challenge(properties, [Auth0Constants.AuthenticationScheme]);
                })
                .AllowAnonymous();

            app.MapGet("/api/bff/fragments/auth-actions", (HttpContext httpContext) =>
                    new RazorComponentResult<AuthActions>(
                        new
                        {
                            IsAuthenticated = httpContext.User.Identity?.IsAuthenticated == true,
                            Email = GetEmailAddress(httpContext.User, audience)
                        }))
                .AllowAnonymous();

            app.MapPost("/api/bff/logout", async (HttpContext httpContext) =>
            {
                var properties = new LogoutAuthenticationPropertiesBuilder()
                    .WithRedirectUri("/")
                    .Build();

                await httpContext.SignOutAsync(Auth0Constants.AuthenticationScheme, properties);
                await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return Results.Empty;
            });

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

    private static bool IsLocalReturnUrl(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl)
        && returnUrl[0] == '/'
        && (returnUrl.Length == 1 || (returnUrl[1] != '/' && returnUrl[1] != '\\'));
}
