using Chiya.Api.Dtos.Social;
using Chiya.Api.Exceptions;
using Chiya.Api.Extensions;
using Chiya.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chiya.Api.Controllers;

[ApiController]
[Route("v1/social")]
[Authorize]
public class SocialController(ICounterService counterService, IEntityExistenceChecker existenceChecker) : ControllerBase
{
    [HttpPost("follow/{userId:guid}")]
    public async Task<ActionResult<FollowResponseDto>> Follow(Guid userId, CancellationToken cancellationToken)
    {
        var callerId = User.GetUserId();
        if (userId == callerId)
        {
            throw new ValidationApiException("Cannot follow yourself", new { field = "userId" });
        }

        if (!await existenceChecker.UserExistsAsync(userId, cancellationToken))
        {
            throw new NotFoundApiException();
        }

        await counterService.ApplyFollowAsync(callerId, userId, cancellationToken);
        return Ok(new FollowResponseDto(callerId, userId, true));
    }

    [HttpDelete("follow/{userId:guid}")]
    public async Task<ActionResult<FollowResponseDto>> Unfollow(Guid userId, CancellationToken cancellationToken)
    {
        var callerId = User.GetUserId();
        await counterService.RemoveFollowAsync(callerId, userId, cancellationToken);
        return Ok(new FollowResponseDto(callerId, userId, false));
    }
}
