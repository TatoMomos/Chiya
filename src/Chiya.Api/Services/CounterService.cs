using Chiya.Api.Data;
using Chiya.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Chiya.Api.Services;

public class CounterService(ChiyaDbContext db) : ICounterService
{
    public async Task ApplyFollowAsync(Guid followerId, Guid followingId, CancellationToken cancellationToken = default)
    {
        var exists = await db.Follows.AnyAsync(f => f.FollowerId == followerId && f.FollowingId == followingId, cancellationToken);
        if (exists)
        {
            return;
        }

        db.Follows.Add(new Follow { FollowerId = followerId, FollowingId = followingId });

        var caller = await db.Profiles.FirstAsync(u => u.Id == followerId, cancellationToken);
        var target = await db.Profiles.FirstAsync(u => u.Id == followingId, cancellationToken);
        caller.FollowingCount++;
        target.FollowerCount++;

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveFollowAsync(Guid followerId, Guid followingId, CancellationToken cancellationToken = default)
    {
        var follow = await db.Follows.FirstOrDefaultAsync(f => f.FollowerId == followerId && f.FollowingId == followingId, cancellationToken);
        if (follow is null)
        {
            return;
        }

        db.Follows.Remove(follow);

        var caller = await db.Profiles.FirstAsync(u => u.Id == followerId, cancellationToken);
        var target = await db.Profiles.FirstAsync(u => u.Id == followingId, cancellationToken);
        caller.FollowingCount = Math.Max(0, caller.FollowingCount - 1);
        target.FollowerCount = Math.Max(0, target.FollowerCount - 1);

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<(int TotalLikes, bool IsLikedByMe)> ApplyLikeAsync(Guid userId, LikeTargetType targetType, Guid targetId, CancellationToken cancellationToken = default)
    {
        var existing = await db.Likes.FirstOrDefaultAsync(
            l => l.UserId == userId && l.TargetType == targetType && l.TargetId == targetId, cancellationToken);
        if (existing is not null)
        {
            return (await GetTotalLikesAsync(targetType, targetId, cancellationToken), true);
        }

        db.Likes.Add(new Like { UserId = userId, TargetType = targetType, TargetId = targetId });
        var total = await AdjustTargetLikeCountAsync(targetType, targetId, delta: 1, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return (total, true);
    }

    public async Task<(int TotalLikes, bool IsLikedByMe)> RemoveLikeAsync(Guid userId, LikeTargetType targetType, Guid targetId, CancellationToken cancellationToken = default)
    {
        var existing = await db.Likes.FirstOrDefaultAsync(
            l => l.UserId == userId && l.TargetType == targetType && l.TargetId == targetId, cancellationToken);
        if (existing is null)
        {
            return (await GetTotalLikesAsync(targetType, targetId, cancellationToken), false);
        }

        db.Likes.Remove(existing);
        var total = await AdjustTargetLikeCountAsync(targetType, targetId, delta: -1, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return (total, false);
    }

    public Task<bool> IsLikedAsync(Guid userId, LikeTargetType targetType, Guid targetId, CancellationToken cancellationToken = default) =>
        db.Likes.AnyAsync(l => l.UserId == userId && l.TargetType == targetType && l.TargetId == targetId, cancellationToken);

    public async Task OnCommentCreatedAsync(Guid reviewId, CancellationToken cancellationToken = default)
    {
        var review = await db.Reviews.FirstAsync(r => r.Id == reviewId, cancellationToken);
        review.TotalComments++;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task OnCommentDeletedAsync(Guid reviewId, CancellationToken cancellationToken = default)
    {
        var review = await db.Reviews.FirstAsync(r => r.Id == reviewId, cancellationToken);
        review.TotalComments = Math.Max(0, review.TotalComments - 1);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RecalculatePlaceRatingAsync(Guid placeId, CancellationToken cancellationToken = default)
    {
        var place = await db.Places.FirstAsync(p => p.Id == placeId, cancellationToken);
        var ratings = await db.Reviews.Where(r => r.PlaceId == placeId).Select(r => r.Rating).ToListAsync(cancellationToken);

        place.TotalReviews = ratings.Count;
        place.AggregateRating = ratings.Count == 0 ? 0m : Math.Round(ratings.Average(), 1, MidpointRounding.AwayFromZero);

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Place has no TotalLikes column (no displayed count, per spec) — always a live COUNT() for that target type.</summary>
    private async Task<int> GetTotalLikesAsync(LikeTargetType targetType, Guid targetId, CancellationToken cancellationToken)
    {
        if (targetType == LikeTargetType.Place)
        {
            return await db.Likes.CountAsync(l => l.TargetType == LikeTargetType.Place && l.TargetId == targetId, cancellationToken);
        }

        return targetType switch
        {
            LikeTargetType.Review => (await db.Reviews.FirstAsync(r => r.Id == targetId, cancellationToken)).TotalLikes,
            LikeTargetType.Comment => (await db.Comments.FirstAsync(c => c.Id == targetId, cancellationToken)).TotalLikes,
            LikeTargetType.List => (await db.FoodLists.FirstAsync(l => l.Id == targetId, cancellationToken)).TotalLikes,
            _ => throw new ArgumentOutOfRangeException(nameof(targetType)),
        };
    }

    private async Task<int> AdjustTargetLikeCountAsync(LikeTargetType targetType, Guid targetId, int delta, CancellationToken cancellationToken)
    {
        switch (targetType)
        {
            case LikeTargetType.Place:
                // No counter column to adjust — count is derived live from Likes after the row above is added/removed.
                return await db.Likes.CountAsync(l => l.TargetType == LikeTargetType.Place && l.TargetId == targetId, cancellationToken) + delta;
            case LikeTargetType.Review:
            {
                var review = await db.Reviews.FirstAsync(r => r.Id == targetId, cancellationToken);
                review.TotalLikes = Math.Max(0, review.TotalLikes + delta);
                return review.TotalLikes;
            }
            case LikeTargetType.Comment:
            {
                var comment = await db.Comments.FirstAsync(c => c.Id == targetId, cancellationToken);
                comment.TotalLikes = Math.Max(0, comment.TotalLikes + delta);
                return comment.TotalLikes;
            }
            case LikeTargetType.List:
            {
                var list = await db.FoodLists.FirstAsync(l => l.Id == targetId, cancellationToken);
                list.TotalLikes = Math.Max(0, list.TotalLikes + delta);
                return list.TotalLikes;
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(targetType));
        }
    }
}
