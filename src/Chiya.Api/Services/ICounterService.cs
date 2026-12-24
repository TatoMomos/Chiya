using Chiya.Api.Models;

namespace Chiya.Api.Services;

/// <summary>
/// Owns every denormalized counter mutation (follow/like/comment counts, place rating).
/// Each method issues one <c>SaveChangesAsync</c>, giving atomicity between the primary
/// row and its counter for free without an explicit transaction.
/// </summary>
public interface ICounterService
{
    Task ApplyFollowAsync(Guid followerId, Guid followingId, CancellationToken cancellationToken = default);

    Task RemoveFollowAsync(Guid followerId, Guid followingId, CancellationToken cancellationToken = default);

    Task<(int TotalLikes, bool IsLikedByMe)> ApplyLikeAsync(Guid userId, LikeTargetType targetType, Guid targetId, CancellationToken cancellationToken = default);

    Task<(int TotalLikes, bool IsLikedByMe)> RemoveLikeAsync(Guid userId, LikeTargetType targetType, Guid targetId, CancellationToken cancellationToken = default);

    Task OnCommentCreatedAsync(Guid reviewId, CancellationToken cancellationToken = default);

    Task OnCommentDeletedAsync(Guid reviewId, CancellationToken cancellationToken = default);

    /// <summary>Always recomputes via AVG()/COUNT() rather than incrementing — self-healing against rating edits.</summary>
    Task RecalculatePlaceRatingAsync(Guid placeId, CancellationToken cancellationToken = default);

    Task<bool> IsLikedAsync(Guid userId, LikeTargetType targetType, Guid targetId, CancellationToken cancellationToken = default);
}
