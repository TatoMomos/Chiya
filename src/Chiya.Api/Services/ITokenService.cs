using Chiya.Api.Models;
using Chiya.Api.Models.Identity;

namespace Chiya.Api.Services;

public interface ITokenService
{
    /// <summary>Mints a signed JWT access token carrying the domain user id, Identity user id, and username.</summary>
    string CreateAccessToken(ApplicationUser applicationUser, User domainUser);

    int AccessTokenLifetimeSeconds { get; }

    /// <summary>Generates a new opaque refresh token. Only <c>TokenHash</c> should ever be persisted.</summary>
    (string RawToken, string TokenHash, DateTimeOffset ExpiresAt) CreateRefreshToken();

    string HashRefreshToken(string rawToken);
}
