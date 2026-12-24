using Chiya.Api.Dtos.Users;

namespace Chiya.Api.Services;

public interface IUserProfileService
{
    Task<UserStatsDto> GetStatsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<bool> IsFollowedByAsync(Guid targetUserId, Guid callerUserId, CancellationToken cancellationToken = default);

    /// <summary>Batched follow lookup for list endpoints — avoids one query per row.</summary>
    Task<HashSet<Guid>> GetFollowedIdsAsync(Guid callerUserId, IEnumerable<Guid> candidateUserIds, CancellationToken cancellationToken = default);
}
