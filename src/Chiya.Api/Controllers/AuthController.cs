using Chiya.Api.Dtos.Auth;
using Chiya.Api.Dtos.Common;
using Chiya.Api.Extensions;
using Chiya.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chiya.Api.Controllers;

[ApiController]
[Route("v1/auth")]
[Authorize]
public class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("login/google")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> LoginGoogle(GoogleLoginRequest request, CancellationToken cancellationToken)
    {
        var response = await authService.LoginWithGoogleAsync(request.IdToken, cancellationToken);
        return Ok(response);
    }

    /// <summary>Apple Sign-In is out of scope for this pass — a real, predictable response rather than a silent 404 or a faked success.</summary>
    [HttpPost("login/apple")]
    [AllowAnonymous]
    public IActionResult LoginApple() =>
        StatusCode(StatusCodes.Status501NotImplemented,
            new ErrorResponse("NOT_IMPLEMENTED", "Apple Sign-In is not yet supported."));

    /// <summary>Anonymous — requiring a valid access token to refresh would be self-defeating (refresh exists because the access token expired).</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshRequest request, CancellationToken cancellationToken)
    {
        var response = await authService.RefreshAsync(request.RefreshToken, cancellationToken);
        return Ok(response);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(User.GetApplicationUserId(), cancellationToken);
        return NoContent();
    }
}
