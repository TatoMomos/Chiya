namespace Chiya.Api.Services;

public record ExternalIdentity(string ProviderUserId, string? Email, string? Name);

/// <summary>
/// One implementation per OAuth provider, resolved via keyed DI (e.g. "google").
/// Keeps <see cref="IAuthService"/> provider-agnostic so Apple Sign-In can be added later
/// as another keyed implementation without touching login orchestration.
/// </summary>
public interface IExternalIdentityVerifier
{
    Task<ExternalIdentity> VerifyAsync(string token, CancellationToken cancellationToken = default);
}
