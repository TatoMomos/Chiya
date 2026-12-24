using Chiya.Api.Dtos.Auth;

namespace Chiya.Api.Services;

public interface IAuthService
{
    Task<AuthResponse> LoginWithGoogleAsync(string idToken, CancellationToken cancellationToken = default);

    Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>Revokes every currently-active refresh token for the given Identity user.</summary>
    Task LogoutAsync(Guid applicationUserId, CancellationToken cancellationToken = default);

    /// <summary>
    /// TEST-ONLY: finds-or-creates a user by username, bypassing external identity verification
    /// entirely, then issues tokens through the same path as a real login. Callers must restrict
    /// this to Development themselves (see <c>DevController</c>) — this method has no such guard.
    /// </summary>
    Task<AuthResponse> DevLoginAsync(string username, CancellationToken cancellationToken = default);
}
