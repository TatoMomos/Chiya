using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Chiya.Api.Data;
using Chiya.Api.Dtos.Auth;
using Chiya.Api.Exceptions;
using Chiya.Api.Models;
using Chiya.Api.Models.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chiya.Api.Services;

public class AuthService(
    ChiyaDbContext db,
    UserManager<ApplicationUser> userManager,
    ITokenService tokenService,
    [FromKeyedServices("google")] IExternalIdentityVerifier googleVerifier) : IAuthService
{
    private const string GoogleLoginProvider = "Google";

    public async Task<AuthResponse> LoginWithGoogleAsync(string idToken, CancellationToken cancellationToken = default)
    {
        var identity = await googleVerifier.VerifyAsync(idToken, cancellationToken);

        var appUser = await userManager.FindByLoginAsync(GoogleLoginProvider, identity.ProviderUserId);
        var isNewUser = false;
        User domainUser;

        if (appUser is not null)
        {
            domainUser = await db.Profiles.FirstAsync(u => u.Id == appUser.DomainUserId, cancellationToken);
        }
        else
        {
            // Link to an existing account with a matching email (e.g. from a future second
            // OAuth provider) rather than creating a duplicate profile.
            appUser = !string.IsNullOrEmpty(identity.Email)
                ? await userManager.FindByEmailAsync(identity.Email)
                : null;

            if (appUser is not null)
            {
                domainUser = await db.Profiles.FirstAsync(u => u.Id == appUser.DomainUserId, cancellationToken);
            }
            else
            {
                (appUser, domainUser) = await CreateAccountAsync(identity, cancellationToken);
                isNewUser = true;
            }

            var loginResult = await userManager.AddLoginAsync(appUser, new UserLoginInfo(GoogleLoginProvider, identity.ProviderUserId, GoogleLoginProvider));
            if (!loginResult.Succeeded)
            {
                throw new UpstreamApiException("Failed to link Google account", new { errors = loginResult.Errors.Select(e => e.Description) });
            }
        }

        return await IssueTokensAsync(appUser, domainUser, isNewUser, cancellationToken);
    }

    public async Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var hash = tokenService.HashRefreshToken(refreshToken);
        var stored = await db.RefreshTokens
            .Include(t => t.ApplicationUser)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (stored is null)
        {
            throw new UnauthorizedApiException("Invalid refresh token");
        }

        if (stored.RevokedAt is not null)
        {
            // A previously-rotated token being presented again is a compromise signal —
            // kill every other active session for this user.
            var activeTokens = await db.RefreshTokens
                .Where(t => t.ApplicationUserId == stored.ApplicationUserId && t.RevokedAt == null)
                .ToListAsync(cancellationToken);
            foreach (var active in activeTokens)
            {
                active.RevokedAt = DateTimeOffset.UtcNow;
            }
            await db.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedApiException("Refresh token has already been used");
        }

        if (stored.ExpiresAt < DateTimeOffset.UtcNow)
        {
            throw new UnauthorizedApiException("Refresh token has expired");
        }

        var domainUser = await db.Profiles.FirstAsync(u => u.Id == stored.ApplicationUser.DomainUserId, cancellationToken);

        var (rawToken, tokenHash, expiresAt) = tokenService.CreateRefreshToken();
        stored.RevokedAt = DateTimeOffset.UtcNow;
        stored.ReplacedByTokenHash = tokenHash;
        db.RefreshTokens.Add(new RefreshToken
        {
            ApplicationUserId = stored.ApplicationUserId,
            TokenHash = tokenHash,
            ExpiresAt = expiresAt,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);

        var accessToken = tokenService.CreateAccessToken(stored.ApplicationUser, domainUser);
        return new AuthResponse(accessToken, rawToken, tokenService.AccessTokenLifetimeSeconds,
            new AuthUserDto(domainUser.Id, domainUser.Username, domainUser.FullName, false));
    }

    public async Task<AuthResponse> DevLoginAsync(string username, CancellationToken cancellationToken = default)
    {
        // Looked up by the domain Username (unique, e.g. "alice") — not ApplicationUser.UserName,
        // which CreateAccountAsync sets to the synthesized "{username}@dev.local" email instead.
        var domainUser = await db.Profiles.FirstOrDefaultAsync(u => u.Username == username, cancellationToken);
        var isNewUser = false;
        ApplicationUser appUser;

        if (domainUser is not null)
        {
            appUser = await userManager.Users.FirstAsync(u => u.DomainUserId == domainUser.Id, cancellationToken);
        }
        else
        {
            var identity = new ExternalIdentity(ProviderUserId: $"dev:{username}", Email: $"{username}@dev.local", Name: username);
            (appUser, domainUser) = await CreateAccountAsync(identity, cancellationToken);
            isNewUser = true;
        }

        return await IssueTokensAsync(appUser, domainUser, isNewUser, cancellationToken);
    }

    public async Task LogoutAsync(Guid applicationUserId, CancellationToken cancellationToken = default)
    {
        var activeTokens = await db.RefreshTokens
            .Where(t => t.ApplicationUserId == applicationUserId && t.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in activeTokens)
        {
            token.RevokedAt = DateTimeOffset.UtcNow;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<AuthResponse> IssueTokensAsync(ApplicationUser appUser, User domainUser, bool isNewUser, CancellationToken cancellationToken)
    {
        var accessToken = tokenService.CreateAccessToken(appUser, domainUser);
        var (rawToken, tokenHash, expiresAt) = tokenService.CreateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            ApplicationUserId = appUser.Id,
            TokenHash = tokenHash,
            ExpiresAt = expiresAt,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);

        return new AuthResponse(accessToken, rawToken, tokenService.AccessTokenLifetimeSeconds,
            new AuthUserDto(domainUser.Id, domainUser.Username, domainUser.FullName, isNewUser));
    }

    private async Task<(ApplicationUser AppUser, User DomainUser)> CreateAccountAsync(ExternalIdentity identity, CancellationToken cancellationToken)
    {
        var username = await GenerateUniqueUsernameAsync(identity.Name, identity.Email, cancellationToken);
        var domainUser = new User { Username = username, FullName = identity.Name ?? username };

        var appUser = new ApplicationUser
        {
            UserName = identity.Email ?? $"{username}@chiya.local",
            Email = identity.Email,
            EmailConfirmed = !string.IsNullOrEmpty(identity.Email),
            DomainUser = domainUser,
        };

        var createResult = await userManager.CreateAsync(appUser);
        if (!createResult.Succeeded)
        {
            throw new UpstreamApiException("Failed to create account", new { errors = createResult.Errors.Select(e => e.Description) });
        }

        return (appUser, domainUser);
    }

    private async Task<string> GenerateUniqueUsernameAsync(string? name, string? email, CancellationToken cancellationToken)
    {
        var seed = Slugify(name);
        if (seed.Length == 0)
        {
            seed = Slugify(email?.Split('@')[0]);
        }
        if (seed.Length == 0)
        {
            seed = "user";
        }

        var candidate = seed;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            if (!await db.Profiles.AnyAsync(u => u.Username == candidate, cancellationToken))
            {
                return candidate;
            }
            candidate = $"{seed}-{RandomHex(4)}";
        }

        return $"user-{Guid.NewGuid():N}"[..13];
    }

    private static string Slugify(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var slug = Regex.Replace(input.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-");
        return slug.Trim('-');
    }

    private static string RandomHex(int length) =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes((length + 1) / 2))[..length].ToLowerInvariant();
}
