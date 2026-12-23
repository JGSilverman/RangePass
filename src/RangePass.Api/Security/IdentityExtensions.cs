using System.Security.Claims;

namespace RangePass.Api.Security;

public static class IdentityExtensions
{
    /// <summary>
    /// The signed-in user's Identity user ID, from the token's name identifier claim.
    /// Only call this on an authenticated request; it throws if the claim is missing.
    /// </summary>
    public static string GetUserId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        return principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("The authenticated user has no name identifier claim.");
    }
}
