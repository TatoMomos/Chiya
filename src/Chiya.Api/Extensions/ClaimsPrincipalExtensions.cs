using System.Security.Claims;
using Chiya.Api.Exceptions;

namespace Chiya.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// The domain <c>Models.User.Id</c> carried on the JWT — ownership checks throughout
    /// the API compare against this, never against the ASP.NET Core Identity user id.
    /// </summary>
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (value is null || !Guid.TryParse(value, out var id))
        {
            throw new UnauthorizedApiException();
        }

        return id;
    }

    /// <summary>The Identity <c>ApplicationUser.Id</c> carried on the JWT — used only where a
    /// caller needs to touch Identity/refresh-token rows (e.g. logout), never for ownership checks.</summary>
    public static Guid GetApplicationUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimNames.ApplicationUserId);
        if (value is null || !Guid.TryParse(value, out var id))
        {
            throw new UnauthorizedApiException();
        }

        return id;
    }
}
