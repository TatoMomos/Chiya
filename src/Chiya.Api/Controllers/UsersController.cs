using Chiya.Api.Data;
using Chiya.Api.Dtos.Common;
using Chiya.Api.Dtos.Lists;
using Chiya.Api.Dtos.Reviews;
using Chiya.Api.Dtos.Social;
using Chiya.Api.Dtos.Users;
using Chiya.Api.Exceptions;
using Chiya.Api.Extensions;
using Chiya.Api.Mapping;
using Chiya.Api.Models;
using Chiya.Api.Pagination;
using Chiya.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chiya.Api.Controllers;

[ApiController]
[Route("v1/users")]
[Authorize]
public class UsersController(
    ChiyaDbContext db,
    IUserProfileService userProfileService,
    IEntityExistenceChecker existenceChecker) : ControllerBase
{
    [HttpGet("me")]
    public async Task<ActionResult<MeProfileDto>> GetMe(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var user = await db.Profiles.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundApiException();
        var stats = await userProfileService.GetStatsAsync(userId, cancellationToken);
        return Ok(new MeProfileDto(user.Id, user.Username, user.FullName, user.ProfilePicture, stats));
    }

    [HttpGet("{userId:guid}")]
    public async Task<ActionResult<PublicProfileDto>> GetUser(Guid userId, CancellationToken cancellationToken)
    {
        var callerId = User.GetUserId();
        var user = await db.Profiles.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundApiException();
        var stats = await userProfileService.GetStatsAsync(userId, cancellationToken);
        var isFollowedByMe = await userProfileService.IsFollowedByAsync(userId, callerId, cancellationToken);
        return Ok(new PublicProfileDto(user.Id, user.Username, user.FullName, user.ProfilePicture, stats, isFollowedByMe));
    }

    [HttpPut("me")]
    public async Task<ActionResult<MeProfileDto>> UpdateMe(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var user = await db.Profiles.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundApiException();

        if (request.FullName is not null)
        {
            user.FullName = request.FullName;
        }

        if (request.ProfilePicture is not null)
        {
            user.ProfilePicture = request.ProfilePicture;
        }

        await db.SaveChangesAsync(cancellationToken);

        var stats = await userProfileService.GetStatsAsync(userId, cancellationToken);
        return Ok(new MeProfileDto(user.Id, user.Username, user.FullName, user.ProfilePicture, stats));
    }

    [HttpGet("{userId:guid}/reviews")]
    public async Task<ActionResult<CursorPage<ReviewDto>>> GetUserReviews(
        Guid userId, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        if (!await existenceChecker.UserExistsAsync(userId, cancellationToken))
        {
            throw new NotFoundApiException();
        }

        var take = CursorPaging.ValidateLimit(limit);
        var callerId = User.GetUserId();
        var canSeePrivate = userId == callerId || await userProfileService.IsFollowedByAsync(userId, callerId, cancellationToken);

        var query = db.Reviews.WithDetails().Where(r => r.CreatedById == userId && (r.SharePublicly || canSeePrivate));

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

    [HttpGet("{userId:guid}/lists")]
    public async Task<ActionResult<PagedResult<FoodListSummaryDto>>> GetUserLists(
        Guid userId, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        if (!await existenceChecker.UserExistsAsync(userId, cancellationToken))
        {
            throw new NotFoundApiException();
        }

        var (p, ps) = OffsetPaging.Validate(page, pageSize);
        var callerId = User.GetUserId();
        var canSeePrivate = userId == callerId;

        var baseQuery = db.FoodLists.WithCreatedBy().Where(l => l.CreatedById == userId && (l.IsPublic || canSeePrivate));
        var total = await baseQuery.CountAsync(cancellationToken);
        var items = await baseQuery.OrderByDescending(l => l.CreatedAt).Skip((p - 1) * ps).Take(ps).ToListAsync(cancellationToken);

        return Ok(new PagedResult<FoodListSummaryDto>(items.Select(l => l.ToSummaryDto()).ToList(), total, p, ps));
    }

    [HttpGet("{userId:guid}/followers")]
    public async Task<ActionResult<PagedResult<UserSummaryDto>>> GetFollowers(
        Guid userId, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        if (!await existenceChecker.UserExistsAsync(userId, cancellationToken))
        {
            throw new NotFoundApiException();
        }

        var (p, ps) = OffsetPaging.Validate(page, pageSize);
        var callerId = User.GetUserId();

        var baseQuery = db.Follows.Where(f => f.FollowingId == userId).Include(f => f.Follower);
        var total = await baseQuery.CountAsync(cancellationToken);
        var rows = await baseQuery.OrderByDescending(f => f.CreatedAt).Skip((p - 1) * ps).Take(ps).ToListAsync(cancellationToken);

        var followerIds = rows.Select(f => f.Follower.Id).ToList();
        var followedByMe = await userProfileService.GetFollowedIdsAsync(callerId, followerIds, cancellationToken);

        var dtos = rows.Select(f => new UserSummaryDto(f.Follower.Id, f.Follower.Username, f.Follower.ProfilePicture, followedByMe.Contains(f.Follower.Id))).ToList();
        return Ok(new PagedResult<UserSummaryDto>(dtos, total, p, ps));
    }

    [HttpGet("{userId:guid}/following")]
    public async Task<ActionResult<PagedResult<UserSummaryDto>>> GetFollowing(
        Guid userId, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        if (!await existenceChecker.UserExistsAsync(userId, cancellationToken))
        {
            throw new NotFoundApiException();
        }

        var (p, ps) = OffsetPaging.Validate(page, pageSize);
        var callerId = User.GetUserId();

        var baseQuery = db.Follows.Where(f => f.FollowerId == userId).Include(f => f.Following);
        var total = await baseQuery.CountAsync(cancellationToken);
        var rows = await baseQuery.OrderByDescending(f => f.CreatedAt).Skip((p - 1) * ps).Take(ps).ToListAsync(cancellationToken);

        var followingIds = rows.Select(f => f.Following.Id).ToList();
        var followedByMe = await userProfileService.GetFollowedIdsAsync(callerId, followingIds, cancellationToken);

        var dtos = rows.Select(f => new UserSummaryDto(f.Following.Id, f.Following.Username, f.Following.ProfilePicture, followedByMe.Contains(f.Following.Id))).ToList();
        return Ok(new PagedResult<UserSummaryDto>(dtos, total, p, ps));
    }
}
