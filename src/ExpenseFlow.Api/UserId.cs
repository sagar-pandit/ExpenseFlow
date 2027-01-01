using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ExpenseFlow.Api;

public static class UserId
{
    private const string Subject = JwtRegisteredClaimNames.Sub;

    /// <summary>
    /// Keeps "sub" under its own name. By default it gets the same claim type as "nameid", so the two can't be told
    /// apart. Other claims, such as roles, are still mapped.
    /// </summary>
    public static void KeepSubjectClaim(JwtBearerOptions options)
    {
        foreach (var handler in options.TokenHandlers.OfType<JsonWebTokenHandler>())
            handler.InboundClaimTypeMap.Remove(Subject);
    }

    /// <summary>
    /// The token's "sub", or null if it is missing or unusable. SQL Server ignores trailing spaces when comparing,
    /// so an ID with spaces around it could match another user's claims.
    /// </summary>
    public static string? Find(ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(Subject);
        return string.IsNullOrWhiteSpace(id) || id != id.Trim() ? null : id;
    }
}
