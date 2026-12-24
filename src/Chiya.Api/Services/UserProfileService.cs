using Chiya.Api.Data;
using Chiya.Api.Dtos.Users;
using Microsoft.EntityFrameworkCore;

namespace Chiya.Api.Services;

public class UserProfileService(ChiyaDbContext db) : IUserProfileService
{
    public async Task<UserStatsDto> GetStatsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Profiles.FirstAsync(u => u.Id == userId, cancellationToken);
        var ratings = await db.Reviews.Where(r => r.CreatedById == userId).Select(r => r.Rating).ToListAsync(cancellationToken);
        var avg = ratings.Count == 0 ? 0m : Math.Round(ratings.Average(), 1, MidpointRounding.AwayFromZero);

        return new UserStatsDto(user.FollowerCount, user.FollowingCount, ratings.Count, avg);
    }

    public Task<bool> IsFollowedByAsync(Guid targetUserId, Guid callerUserId, CancellationToken cancellationToken = default) =>
        db.Follows.AnyAsync(f => f.FollowerId == callerUserId && f.FollowingId == targetUserId, cancellationToken);

    public async Task<HashSet<Guid>> GetFollowedIdsAsync(Guid callerUserId, IEnumerable<Guid> candidateUserIds, CancellationToken cancellationToken = default)
    {
        var ids = candidateUserIds.ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var followed = await db.Follows
            .Where(f => f.FollowerId == callerUserId && ids.Contains(f.FollowingId))
            .Select(f => f.FollowingId)
            .ToListAsync(cancellationToken);

        return [.. followed];
    }
}
