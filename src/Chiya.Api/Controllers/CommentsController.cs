using Chiya.Api.Data;
using Chiya.Api.Dtos.Comments;
using Chiya.Api.Dtos.Common;
using Chiya.Api.Exceptions;
using Chiya.Api.Extensions;
using Chiya.Api.Models;
using Chiya.Api.Pagination;
using Chiya.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chiya.Api.Controllers;

[ApiController]
[Route("v1")]
[Authorize]
public class CommentsController(
    ChiyaDbContext db,
    ICounterService counterService,
    IEntityExistenceChecker existenceChecker,
    IUserProfileService userProfileService,
    ITextSanitizer sanitizer) : ControllerBase
{
    private const int TextMaxLength = 1000;

    [HttpGet("reviews/{reviewId:guid}/comments")]
    public async Task<ActionResult<CursorPage<CommentDto>>> GetComments(
        Guid reviewId, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        var callerId = User.GetUserId();
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.Id == reviewId, cancellationToken)
            ?? throw new NotFoundApiException();

        if (!review.SharePublicly && review.CreatedById != callerId)
        {
            var isFollowing = await userProfileService.IsFollowedByAsync(review.CreatedById, callerId, cancellationToken);
            if (!isFollowing)
            {
                throw new NotFoundApiException();
            }
        }

        var take = CursorPaging.ValidateLimit(limit);
        var query = db.Comments.Include(c => c.CreatedBy).Where(c => c.ReviewId == reviewId);

        if (CursorCodec.DecodeCreatedAt(cursor) is { } cursorCreatedAt)
        {
            query = query.Where(c => c.CreatedAt > cursorCreatedAt);
        }

        var rows = await query.OrderBy(c => c.CreatedAt).Take(take + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > take;
        var page = rows.Take(take).ToList();

        var pageIds = page.Select(c => c.Id).ToList();
        var likedIds = await db.Likes
            .Where(l => l.UserId == callerId && l.TargetType == LikeTargetType.Comment && pageIds.Contains(l.TargetId))
            .Select(l => l.TargetId).ToHashSetAsync(cancellationToken);

        var dtos = page.Select(c => ToDto(c, likedIds.Contains(c.Id))).ToList();
        var nextCursor = hasMore ? CursorCodec.Encode(page[^1].CreatedAt.ToString("O")) : null;

        return Ok(new CursorPage<CommentDto>(dtos, nextCursor));
    }

    [HttpPost("reviews/{reviewId:guid}/comments")]
    public async Task<ActionResult<CommentDto>> Create(Guid reviewId, CreateCommentRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!await existenceChecker.ReviewVisibleToAsync(reviewId, userId, cancellationToken))
        {
            throw new NotFoundApiException("Review not found");
        }

        var comment = new Comment
        {
            ReviewId = reviewId,
            CreatedById = userId,
            Text = sanitizer.Sanitize(request.Text, TextMaxLength),
        };
        db.Comments.Add(comment);
        await db.SaveChangesAsync(cancellationToken);
        await counterService.OnCommentCreatedAsync(reviewId, cancellationToken);

        var loaded = await db.Comments.Include(c => c.CreatedBy).FirstAsync(c => c.Id == comment.Id, cancellationToken);
        return CreatedAtAction(nameof(GetComments), new { reviewId }, ToDto(loaded, isLikedByMe: false));
    }

    [HttpPut("comments/{commentId:guid}")]
    public async Task<ActionResult<CommentDto>> Update(Guid commentId, UpdateCommentRequest request, CancellationToken cancellationToken)
    {
        var comment = await db.Comments.Include(c => c.CreatedBy).FirstOrDefaultAsync(c => c.Id == commentId, cancellationToken)
            ?? throw new NotFoundApiException();

        var callerId = User.GetUserId();
        if (comment.CreatedById != callerId)
        {
            throw new ForbiddenApiException();
        }

        comment.Text = sanitizer.Sanitize(request.Text, TextMaxLength);
        await db.SaveChangesAsync(cancellationToken);

        var isLikedByMe = await db.Likes.AnyAsync(
            l => l.UserId == callerId && l.TargetType == LikeTargetType.Comment && l.TargetId == commentId, cancellationToken);
        return Ok(ToDto(comment, isLikedByMe));
    }

    [HttpDelete("comments/{commentId:guid}")]
    public async Task<IActionResult> Delete(Guid commentId, CancellationToken cancellationToken)
    {
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId, cancellationToken)
            ?? throw new NotFoundApiException();

        if (comment.CreatedById != User.GetUserId())
        {
            throw new ForbiddenApiException();
        }

        var reviewId = comment.ReviewId;

        var orphanedLikes = await db.Likes
            .Where(l => l.TargetType == LikeTargetType.Comment && l.TargetId == commentId)
            .ToListAsync(cancellationToken);
        db.Likes.RemoveRange(orphanedLikes);
        db.Comments.Remove(comment);
        await db.SaveChangesAsync(cancellationToken);

        await counterService.OnCommentDeletedAsync(reviewId, cancellationToken);
        return NoContent();
    }

    private static CommentDto ToDto(Comment comment, bool isLikedByMe) => new(
        comment.Id, comment.ReviewId,
        new UserRefDto(comment.CreatedBy.Id, comment.CreatedBy.Username, comment.CreatedBy.ProfilePicture),
        comment.Text, comment.TotalLikes, isLikedByMe, comment.CreatedAt);
}
