using Microsoft.AspNetCore.Identity;

namespace Chiya.Api.Models.Identity;

/// <summary>
/// ASP.NET Core Identity user — holds credentials/external-login identity only.
/// Profile data (username, full name, follower counts) lives on the separate
/// domain <see cref="User"/> row, linked via <see cref="DomainUserId"/>.
/// </summary>
public class ApplicationUser : IdentityUser<Guid>
{
    public Guid DomainUserId { get; set; }
    public User DomainUser { get; set; } = null!;
}
