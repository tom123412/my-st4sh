using System.Security.Claims;

namespace MyStash.CoreApi.Extensions;

internal static class ClaimsPrincipalExtensions
{
    extension(ClaimsPrincipal user)
    {
        public string? GetEmailAddress(string audience)
        {
            var claimTypesEmail = user.FindFirst(ClaimTypes.Email)?.Value;
            return string.IsNullOrWhiteSpace(claimTypesEmail)
                ? user.FindFirst($"{audience}claims/email")?.Value
                : claimTypesEmail;
        }
    }
}
