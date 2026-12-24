using Chiya.Api.Data;
using Chiya.Api.Dtos.Reviews;
using Chiya.Api.Exceptions;
using Chiya.Api.Extensions;
using Chiya.Api.Mapping;
using Chiya.Api.Models;
using Chiya.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chiya.Api.Controllers;

[ApiController]
[Route("v1/reviews")]
[Authorize]
public class ReviewsController(
    ChiyaDbContext db,
    ICounterService counterService,
    IEntityExistenceChecker existenceChecker,
    IUserProfileService userProfileService,
    ITextSanitizer sanitizer) : ControllerBase
{
    private const int MessageMaxLength = 2000;

    [HttpPost]
    public async Task<ActionResult<ReviewDto>> Create(CreateReviewRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!await existenceChecker.PlaceExistsAsync(request.PlaceId, cancellationToken))
        {
            throw new NotFoundApiException("Place not found");
        }

        var tagIds = await ValidateTagIdsAsync(request.TagIds, cancellationToken);

        var review = new Review
        {
            CreatedById = userId,
            PlaceId = request.PlaceId,
            Rating = request.Rating,
            Date = request.Date,
            IsARevisit = request.IsARevisit,
            ReviewMessage = request.ReviewMessage is null ? null : sanitizer.Sanitize(request.ReviewMessage, MessageMaxLength),
            RecommendedItems = request.RecommendedItems is null ? null : sanitizer.Sanitize(request.RecommendedItems, MessageMaxLength),
            SharePublicly = request.SharePublicly,
        };
        db.Reviews.Add(review);
        await db.SaveChangesAsync(cancellationToken);

        if (tagIds.Count > 0)
        {
            db.ReviewTags.AddRange(tagIds.Select(tagId => new ReviewTag { ReviewId = review.Id, TagId = tagId }));
            await db.SaveChangesAsync(cancellationToken);
        }

        await counterService.RecalculatePlaceRatingAsync(request.PlaceId, cancellationToken);

        var loaded = await db.Reviews.WithDetails().FirstAsync(r => r.Id == review.Id, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { reviewId = review.Id }, loaded.ToDto(isLikedByMe: false));
    }

    [HttpGet("{reviewId:guid}")]
    public async Task<ActionResult<ReviewDto>> GetById(Guid reviewId, CancellationToken cancellationToken)
    {
        var callerId = User.GetUserId();
        var review = await db.Reviews.WithDetails().FirstOrDefaultAsync(r => r.Id == reviewId, cancellationToken)
            ?? throw new NotFoundApiException();

        await EnsureVisibleAsync(review, callerId, cancellationToken);

        var isLikedByMe = await db.Likes.AnyAsync(
            l => l.UserId == callerId && l.TargetType == LikeTargetType.Review && l.TargetId == reviewId, cancellationToken);
        return Ok(review.ToDto(isLikedByMe));
    }

    [HttpPut("{reviewId:guid}")]
    public async Task<ActionResult<ReviewDto>> Update(Guid reviewId, UpdateReviewRequest request, CancellationToken cancellationToken)
    {
        var review = await db.Reviews.WithDetails().FirstOrDefaultAsync(r => r.Id == reviewId, cancellationToken)
            ?? throw new NotFoundApiException();

        var callerId = User.GetUserId();
        if (review.CreatedById != callerId)
        {
            throw new ForbiddenApiException();
        }

        var ratingChanged = request.Rating is not null && request.Rating.Value != review.Rating;

        if (request.Rating is not null)
        {
            review.Rating = request.Rating.Value;
        }

        if (request.Date is not null)
        {
            review.Date = request.Date.Value;
        }

        if (request.IsARevisit is not null)
        {
            review.IsARevisit = request.IsARevisit.Value;
        }

        if (request.ReviewMessage is not null)
        {
            review.ReviewMessage = sanitizer.Sanitize(request.ReviewMessage, MessageMaxLength);
        }

        if (request.RecommendedItems is not null)
        {
            review.RecommendedItems = sanitizer.Sanitize(request.RecommendedItems, MessageMaxLength);
        }

        if (request.SharePublicly is not null)
        {
            review.SharePublicly = request.SharePublicly.Value;
        }

        if (request.TagIds is not null)
        {
            var tagIds = await ValidateTagIdsAsync(request.TagIds, cancellationToken);
            var existingTags = await db.ReviewTags.Where(rt => rt.ReviewId == reviewId).ToListAsync(cancellationToken);
            db.ReviewTags.RemoveRange(existingTags);
            db.ReviewTags.AddRange(tagIds.Select(tagId => new ReviewTag { ReviewId = reviewId, TagId = tagId }));
        }

        await db.SaveChangesAsync(cancellationToken);

        if (ratingChanged)
        {
            await counterService.RecalculatePlaceRatingAsync(review.PlaceId, cancellationToken);
        }

        var reloaded = await db.Reviews.WithDetails().FirstAsync(r => r.Id == reviewId, cancellationToken);
        var isLikedByMe = await db.Likes.AnyAsync(
            l => l.UserId == callerId && l.TargetType == LikeTargetType.Review && l.TargetId == reviewId, cancellationToken);
        return Ok(reloaded.ToDto(isLikedByMe));
    }

    [HttpDelete("{reviewId:guid}")]
    public async Task<IActionResult> Delete(Guid reviewId, CancellationToken cancellationToken)
    {
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.Id == reviewId, cancellationToken)
            ?? throw new NotFoundApiException();

        if (review.CreatedById != User.GetUserId())
        {
            throw new ForbiddenApiException();
        }

        var placeId = review.PlaceId;

        // Like.TargetId has no DB FK (polymorphic, by design). Deleting the review cascades to
        // its Comments (FK Cascade), so likes on those comments would also be orphaned — clean
        // up both, not just the review's own likes.
        var commentIds = await db.Comments.Where(c => c.ReviewId == reviewId).Select(c => c.Id).ToListAsync(cancellationToken);
        var orphanedLikes = await db.Likes
            .Where(l => (l.TargetType == LikeTargetType.Review && l.TargetId == reviewId)
                || (l.TargetType == LikeTargetType.Comment && commentIds.Contains(l.TargetId)))
            .ToListAsync(cancellationToken);
        db.Likes.RemoveRange(orphanedLikes);
        db.Reviews.Remove(review);
        await db.SaveChangesAsync(cancellationToken);

        await counterService.RecalculatePlaceRatingAsync(placeId, cancellationToken);
        return NoContent();
    }

    private async Task EnsureVisibleAsync(Review review, Guid callerId, CancellationToken cancellationToken)
    {
        if (review.SharePublicly || review.CreatedById == callerId)
        {
            return;
        }

        var isFollowing = await userProfileService.IsFollowedByAsync(review.CreatedById, callerId, cancellationToken);
        if (!isFollowing)
        {
            throw new NotFoundApiException();
        }
    }

    private async Task<List<Guid>> ValidateTagIdsAsync(List<Guid>? requestedTagIds, CancellationToken cancellationToken)
    {
        var tagIds = (requestedTagIds ?? []).Distinct().ToList();
        if (tagIds.Count == 0)
        {
            return tagIds;
        }

        var existingCount = await db.Tags.CountAsync(t => tagIds.Contains(t.Id), cancellationToken);
        if (existingCount != tagIds.Count)
        {
            throw new ValidationApiException("One or more tagIds do not exist", new { field = "tagIds" });
        }

        return tagIds;
    }
}
