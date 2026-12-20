using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace EVCharge.Api.Infrastructure;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The signed-in user's id, from the access token's <c>sub</c> claim.</summary>
    public static Guid GetUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
            ? id
            : throw new InvalidOperationException("The access token has no valid 'sub' claim.");
}
