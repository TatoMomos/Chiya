using Chiya.Api.Data;
using Chiya.Api.Dtos.Common;
using Chiya.Api.Dtos.Lists;
using Chiya.Api.Dtos.Places;
using Chiya.Api.Dtos.Reviews;
using Chiya.Api.Exceptions;
using Chiya.Api.Extensions;
using Chiya.Api.Mapping;
using Chiya.Api.Models;
using Chiya.Api.Options;
using Chiya.Api.Pagination;
using Chiya.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Chiya.Api.Controllers;

[ApiController]
[Route("v1/places")]
[Authorize]
public class PlacesController(
    ChiyaDbContext db,
    IPlaceSubmissionService placeSubmissionService,
    IEntityExistenceChecker existenceChecker,
    IOptions<GoogleOptions> googleOptions) : ControllerBase
{
    /// <summary>Local-DB-only search this pass — see IGooglePlacesClient for the live enrichment seam.</summary>
    [HttpGet("search")]
    public async Task<ActionResult<PagedResult<PlaceSearchResultDto>>> Search(
        [FromQuery] string q,
        [FromQuery] double? lat,
        [FromQuery] double? lng,
        [FromQuery] int? radius,
        [FromQuery] PlaceCategory? category,
        [FromQuery] PriceRange? priceRange,
        [FromQuery] string? tags,
        [FromQuery] bool? friendsOnly,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            throw new ValidationApiException("q is required", new { field = "q" });
        }

        var (p, ps) = OffsetPaging.Validate(page, pageSize);

        IQueryable<Place> query = lat is not null && lng is not null
            ? db.Places.FromSqlInterpolated($@"
                SELECT * FROM ""Places""
                WHERE ST_DWithin(
                    ""Geom""::geography,
                    ST_SetSRID(ST_MakePoint({lng.Value}, {lat.Value}), 4326)::geography,
                    {radius ?? 3000})")
            : db.Places;

        query = query.Where(pl => EF.Functions.ILike(pl.Name, $"%{q}%"));

        if (category is not null)
        {
            query = query.Where(pl => pl.Category == category);
        }

        if (priceRange is not null)
        {
            query = query.Where(pl => pl.PriceRange == priceRange);
        }

        if (!string.IsNullOrWhiteSpace(tags))
        {
            var tagIds = tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => Guid.TryParse(t, out var tagId)
                    ? tagId
                    : throw new ValidationApiException("tags must be a comma-separated list of tag IDs", new { field = "tags" }))
                .ToList();
            query = query.Where(pl => pl.CuisineTags.Any(ct => tagIds.Contains(ct.TagId)));
        }

        if (friendsOnly == true)
        {
            var callerId = User.GetUserId();
            var followedIds = await db.Follows.Where(f => f.FollowerId == callerId).Select(f => f.FollowingId).ToListAsync(cancellationToken);
            query = query.Where(pl => pl.Reviews.Any(r => followedIds.Contains(r.CreatedById)));
        }

        var total = await query.CountAsync(cancellationToken);
        var places = await query.OrderByDescending(pl => pl.AggregateRating)
            .Skip((p - 1) * ps).Take(ps).ToListAsync(cancellationToken);

        var results = places.Select(pl => new PlaceSearchResultDto(
            pl.Id, pl.ExternalId, pl.Name, pl.Category, new LocationDto(pl.Latitude, pl.Longitude),
            pl.PriceRange, pl.Source, pl.Status, pl.AggregateRating, pl.TotalReviews,
            pl.Source == PlaceSource.Google ? BuildAttribution() : null)).ToList();

        return Ok(new PagedResult<PlaceSearchResultDto>(results, total, p, ps));
    }

    [HttpGet("{placeId:guid}")]
    public async Task<ActionResult<PlaceDetailDto>> GetById(Guid placeId, CancellationToken cancellationToken)
    {
        var place = await db.Places.Include(pl => pl.CuisineTags).ThenInclude(ct => ct.Tag)
            .FirstOrDefaultAsync(pl => pl.Id == placeId, cancellationToken)
            ?? throw new NotFoundApiException();

        var callerId = User.GetUserId();
        var followedIds = await db.Follows.Where(f => f.FollowerId == callerId).Select(f => f.FollowingId).ToListAsync(cancellationToken);
        var friendsWhoVisited = await db.Reviews.Where(r => r.PlaceId == placeId && followedIds.Contains(r.CreatedById))
            .Select(r => r.CreatedBy).Distinct()
            .Select(u => new UserRefDto(u.Id, u.Username, u.ProfilePicture))
            .ToListAsync(cancellationToken);

        var listsFeaturingCount = await db.FoodLists.CountAsync(l => l.PlaceIds.Contains(placeId), cancellationToken);

        var dto = new PlaceDetailDto(
            place.Id, place.ExternalId, place.Name, place.Category, new LocationDto(place.Latitude, place.Longitude),
            place.Address, place.PriceRange, place.Source, place.Status,
            place.Photos,
            null, // Hours: no live Google call this pass — see IGooglePlacesClient
            place.CuisineTags.Select(ct => new TagRefDto(ct.Tag.Id, ct.Tag.Label)).ToList(),
            place.AggregateRating, place.TotalReviews, friendsWhoVisited, listsFeaturingCount,
            place.Source == PlaceSource.Google ? BuildAttribution() : null);

        return Ok(dto);
    }

    [HttpGet("{placeId:guid}/reviews")]
    public async Task<ActionResult<CursorPage<ReviewDto>>> GetPlaceReviews(
        Guid placeId, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        if (!await existenceChecker.PlaceExistsAsync(placeId, cancellationToken))
        {
            throw new NotFoundApiException();
        }

        var take = CursorPaging.ValidateLimit(limit);
        var callerId = User.GetUserId();
        var followedIds = await db.Follows.Where(f => f.FollowerId == callerId).Select(f => f.FollowingId).ToListAsync(cancellationToken);

        var query = db.Reviews.WithDetails().Where(r =>
            r.PlaceId == placeId && (r.SharePublicly || r.CreatedById == callerId || followedIds.Contains(r.CreatedById)));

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

    [HttpGet("{placeId:guid}/lists")]
    public async Task<ActionResult<PagedResult<FoodListSummaryDto>>> GetPlaceLists(
        Guid placeId, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        if (!await existenceChecker.PlaceExistsAsync(placeId, cancellationToken))
        {
            throw new NotFoundApiException();
        }

        var (p, ps) = OffsetPaging.Validate(page, pageSize);
        var callerId = User.GetUserId();

        var baseQuery = db.FoodLists.WithCreatedBy()
            .Where(l => l.PlaceIds.Contains(placeId) && (l.IsPublic || l.CreatedById == callerId));
        var total = await baseQuery.CountAsync(cancellationToken);
        var items = await baseQuery.OrderByDescending(l => l.CreatedAt).Skip((p - 1) * ps).Take(ps).ToListAsync(cancellationToken);

        return Ok(new PagedResult<FoodListSummaryDto>(items.Select(l => l.ToSummaryDto()).ToList(), total, p, ps));
    }

    [HttpPost]
    public async Task<ActionResult<CreatePlaceResponseDto>> Create(CreatePlaceRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var response = await placeSubmissionService.CreateAsync(userId, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { placeId = response.Id }, response);
    }

    [HttpPost("{placeId:guid}/confirm")]
    public async Task<ActionResult<ConfirmPlaceResponseDto>> Confirm(Guid placeId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var response = await placeSubmissionService.ConfirmAsync(placeId, userId, cancellationToken);
        return Ok(response);
    }

    private AttributionDto BuildAttribution() => new("Powered by Google", googleOptions.Value.AttributionLogoUrl);
}
