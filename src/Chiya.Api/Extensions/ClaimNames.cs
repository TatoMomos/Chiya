namespace Chiya.Api.Extensions;

/// <summary>Custom JWT claim type names shared between token minting (<c>JwtTokenService</c>) and reading (<c>ClaimsPrincipalExtensions</c>).</summary>
public static class ClaimNames
{
    /// <summary>The ASP.NET Core Identity (<c>ApplicationUser</c>) id — kept for traceability, not used in ownership checks.</summary>
    public const string ApplicationUserId = "identity_id";

    public const string Username = "username";
}
