using Chiya.Api.Dtos.Auth;
using Chiya.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chiya.Api.Controllers;

/// <summary>
/// TEST-ONLY. Google Sign-In can't be exercised live in this environment — there's no
/// provisioned OAuth client and no browser/Android flow to mint a real ID token. This mints a
/// token through the same <see cref="IAuthService"/> path a real login uses, bypassing external
/// identity verification, so every other authenticated flow can still be exercised end-to-end.
/// Do not model production code on this controller. Never enable outside Development.
/// </summary>
[ApiController]
[Route("v1/dev")]
[AllowAnonymous]
[ApiExplorerSettings(IgnoreApi = true)]
public class DevController(IAuthService authService, IWebHostEnvironment environment) : ControllerBase
{
    public record DevLoginRequest(string Username);

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> DevLogin(DevLoginRequest request, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        var response = await authService.DevLoginAsync(request.Username, cancellationToken);
        return Ok(response);
    }
}
