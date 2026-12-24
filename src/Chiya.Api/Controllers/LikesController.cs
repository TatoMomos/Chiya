using Chiya.Api.Dtos.Likes;
using Chiya.Api.Exceptions;
using Chiya.Api.Extensions;
using Chiya.Api.Models;
using Chiya.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chiya.Api.Controllers;

[ApiController]
[Route("v1/likes")]
[Authorize]
public class LikesController(ICounterService counterService, IEntityExistenceChecker existenceChecker) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<LikeResponseDto>> Like(LikeRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        await EnsureTargetVisibleAsync(request.TargetType, request.TargetId, userId, cancellationToken);

        var (totalLikes, isLikedByMe) = await counterService.ApplyLikeAsync(userId, request.TargetType, request.TargetId, cancellationToken);
        return Ok(new LikeResponseDto(request.TargetType, request.TargetId, totalLikes, isLikedByMe));
    }

    [HttpDelete]
    public async Task<ActionResult<LikeResponseDto>> Unlike(
        [FromQuery] LikeTargetType? targetType, [FromQuery] Guid? targetId, [FromBody] LikeRequest? body, CancellationToken cancellationToken)
    {
        var type = targetType ?? body?.TargetType ?? throw new ValidationApiException("targetType is required", new { field = "targetType" });
        var id = targetId ?? body?.TargetId ?? throw new ValidationApiException("targetId is required", new { field = "targetId" });

        var userId = User.GetUserId();
        // An existing like can always be removed, even if the target has since become private.
        if (!await counterService.IsLikedAsync(userId, type, id, cancellationToken))
        {
            await EnsureTargetVisibleAsync(type, id, userId, cancellationToken);
        }

        var (totalLikes, isLikedByMe) = await counterService.RemoveLikeAsync(userId, type, id, cancellationToken);
        return Ok(new LikeResponseDto(type, id, totalLikes, isLikedByMe));
    }

    private async Task EnsureTargetVisibleAsync(LikeTargetType targetType, Guid targetId, Guid callerId, CancellationToken cancellationToken)
    {
        var exists = targetType switch
        {
            LikeTargetType.Review => await existenceChecker.ReviewVisibleToAsync(targetId, callerId, cancellationToken),
            LikeTargetType.Comment => await existenceChecker.CommentVisibleToAsync(targetId, callerId, cancellationToken),
            LikeTargetType.List => await existenceChecker.ListVisibleToAsync(targetId, callerId, cancellationToken),
            LikeTargetType.Place => await existenceChecker.PlaceExistsAsync(targetId, cancellationToken),
            _ => false,
        };

        if (!exists)
        {
            throw new NotFoundApiException("Like target not found");
        }
    }
}
