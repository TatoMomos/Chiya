using Chiya.Api.Data;
using Chiya.Api.Dtos.Common;
using Chiya.Api.Dtos.Reviews;
using Chiya.Api.Extensions;
using Chiya.Api.Mapping;
using Chiya.Api.Models;
using Chiya.Api.Pagination;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chiya.Api.Controllers;

[ApiController]
[Route("v1/feed")]
[Authorize]
public class FeedController(ChiyaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CursorPage<ReviewDto>>> GetFeed(
        [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        var take = CursorPaging.ValidateLimit(limit);
        var callerId = User.GetUserId();
        var followedIds = await db.Follows.Where(f => f.FollowerId == callerId).Select(f => f.FollowingId).ToListAsync(cancellationToken);

        // Already scoped to followed authors by definition — no additional SharePublicly filter.
        var query = db.Reviews.WithDetails().Where(r => followedIds.Contains(r.CreatedById));

        if (CursorCodec.DecodeDateAndCreatedAt(cursor) is var (cursorDate, cursorCreatedAt))
        {
            query = query.Where(r => r.Date < cursorDate || (r.Date == cursorDate && r.CreatedAt < cursorCreatedAt));
        }

        var rows = await query.OrderByDescending(r => r.Date).ThenByDescending(r => r.CreatedAt)
            .Take(take + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > take;
        var page = rows.Take(take).ToList();

        var pageIds = page.Select(r => r.Id).ToList();
        var likedIds = await db.Likes
            .Where(l => l.UserId == callerId && l.TargetType == LikeTargetType.Review && pageIds.Contains(l.TargetId))
            .Select(l => l.TargetId).ToHashSetAsync(cancellationToken);

        var dtos = page.Select(r => r.ToDto(likedIds.Contains(r.Id))).ToList();
        var nextCursor = hasMore
            ? CursorCodec.Encode(page[^1].Date.ToString("yyyy-MM-dd"), page[^1].CreatedAt.ToString("O"))
            : null;

        return Ok(new CursorPage<ReviewDto>(dtos, nextCursor));
    }
}
