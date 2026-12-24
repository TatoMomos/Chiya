namespace Chiya.Api.Models.Identity;

/// <summary>
/// Only the SHA-256 hash of the raw refresh token is ever persisted — a DB leak
/// alone can't yield a usable token. Rotated on every use; <see cref="ReplacedByTokenHash"/>
/// plus <see cref="RevokedAt"/> lets a reused (already-revoked) token be detected as
/// compromised, at which point every other active token for the user is revoked too.
/// </summary>
public class RefreshToken
{
    public Guid Id { get; set; }
    public Guid ApplicationUserId { get; set; }
    public ApplicationUser ApplicationUser { get; set; } = null!;
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public string? ReplacedByTokenHash { get; set; }
}
