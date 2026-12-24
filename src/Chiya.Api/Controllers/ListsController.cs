using Chiya.Api.Data;
using Chiya.Api.Dtos.Common;
using Chiya.Api.Dtos.Lists;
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
[Route("v1/lists")]
[Authorize]
public class ListsController(ChiyaDbContext db, IEntityExistenceChecker existenceChecker) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<FoodListDetailDto>> Create(CreateListRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var creator = await db.Profiles.FirstAsync(u => u.Id == userId, cancellationToken);

        var list = new FoodList
        {
            CreatedBy = creator,
            Name = request.Name,
            Description = request.Description,
            CoverImage = request.CoverImage,
            IsPublic = request.IsPublic,
            PlaceIds = [],
        };
        db.FoodLists.Add(list);
        await db.SaveChangesAsync(cancellationToken);

        var dto = await BuildDetailAsync(list, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { listId = list.Id }, dto);
    }

    [HttpGet("{listId:guid}")]
    public async Task<ActionResult<FoodListDetailDto>> GetById(Guid listId, CancellationToken cancellationToken)
    {
        var list = await db.FoodLists.Include(l => l.CreatedBy).FirstOrDefaultAsync(l => l.Id == listId, cancellationToken)
            ?? throw new NotFoundApiException();

        if (!list.IsPublic && list.CreatedById != User.GetUserId())
        {
            throw new NotFoundApiException();
        }

        return Ok(await BuildDetailAsync(list, cancellationToken));
    }

    [HttpPut("{listId:guid}")]
    public async Task<ActionResult<FoodListDetailDto>> Update(Guid listId, UpdateListRequest request, CancellationToken cancellationToken)
    {
        var list = await db.FoodLists.Include(l => l.CreatedBy).FirstOrDefaultAsync(l => l.Id == listId, cancellationToken)
            ?? throw new NotFoundApiException();

        if (list.CreatedById != User.GetUserId())
        {
            throw new ForbiddenApiException();
        }

        if (request.Name is not null)
        {
            list.Name = request.Name;
        }

        if (request.Description is not null)
        {
            list.Description = request.Description;
        }

        if (request.CoverImage is not null)
        {
            list.CoverImage = request.CoverImage;
        }

        if (request.IsPublic is not null)
        {
            list.IsPublic = request.IsPublic.Value;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Ok(await BuildDetailAsync(list, cancellationToken));
    }

    [HttpDelete("{listId:guid}")]
    public async Task<IActionResult> Delete(Guid listId, CancellationToken cancellationToken)
    {
        var list = await db.FoodLists.FirstOrDefaultAsync(l => l.Id == listId, cancellationToken)
            ?? throw new NotFoundApiException();

        if (list.CreatedById != User.GetUserId())
        {
            throw new ForbiddenApiException();
        }

        // Like.TargetId has no DB FK (polymorphic, by design) — clean up orphaned Likes explicitly.
        var orphanedLikes = await db.Likes.Where(l => l.TargetType == LikeTargetType.List && l.TargetId == listId).ToListAsync(cancellationToken);
        db.Likes.RemoveRange(orphanedLikes);
        db.FoodLists.Remove(list);
        await db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    [HttpPut("{listId:guid}/places/{placeId:guid}")]
    public async Task<ActionResult<ListPlacesResponseDto>> AddPlace(Guid listId, Guid placeId, CancellationToken cancellationToken)
    {
        var list = await db.FoodLists.FirstOrDefaultAsync(l => l.Id == listId, cancellationToken)
            ?? throw new NotFoundApiException();

        if (list.CreatedById != User.GetUserId())
        {
            throw new ForbiddenApiException();
        }

        if (!await existenceChecker.PlaceExistsAsync(placeId, cancellationToken))
        {
            throw new NotFoundApiException("Place not found");
        }

        if (!list.PlaceIds.Contains(placeId))
        {
            list.PlaceIds = [.. list.PlaceIds, placeId];
            await db.SaveChangesAsync(cancellationToken);
        }

        return Ok(new ListPlacesResponseDto(list.Id, list.PlaceIds));
    }

    [HttpDelete("{listId:guid}/places/{placeId:guid}")]
    public async Task<ActionResult<ListPlacesResponseDto>> RemovePlace(Guid listId, Guid placeId, CancellationToken cancellationToken)
    {
        var list = await db.FoodLists.FirstOrDefaultAsync(l => l.Id == listId, cancellationToken)
            ?? throw new NotFoundApiException();

        if (list.CreatedById != User.GetUserId())
        {
            throw new ForbiddenApiException();
        }

        if (list.PlaceIds.Contains(placeId))
        {
            list.PlaceIds = [.. list.PlaceIds.Where(id => id != placeId)];
            await db.SaveChangesAsync(cancellationToken);
        }

        return Ok(new ListPlacesResponseDto(list.Id, list.PlaceIds));
    }

    private async Task<FoodListDetailDto> BuildDetailAsync(FoodList list, CancellationToken cancellationToken)
    {
        var places = await db.Places.Where(p => list.PlaceIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
        var placeRefs = list.PlaceIds
            .Where(places.ContainsKey)
            .Select(id => new FoodListPlaceRefDto(id, places[id].Name, places[id].Photos.FirstOrDefault()))
            .ToList();

        return new FoodListDetailDto(
            list.Id,
            new UserRefDto(list.CreatedBy.Id, list.CreatedBy.Username, list.CreatedBy.ProfilePicture),
            list.Name, list.Description, list.CoverImage, list.IsPublic, list.TotalLikes, placeRefs);
    }
}
