using Chiya.Api.Exceptions;
using Chiya.Api.Options;
using Google.Apis.Auth;
using Microsoft.Extensions.Options;

namespace Chiya.Api.Services;

public class GoogleIdentityVerifier(IOptions<GoogleOptions> options) : IExternalIdentityVerifier
{
    public async Task<ExternalIdentity> VerifyAsync(string token, CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = [options.Value.ClientId],
            };
            var payload = await GoogleJsonWebSignature.ValidateAsync(token, settings);
            // Accounts are linked by email, so an unverified address could be used to take over someone else's account.
            if (!payload.EmailVerified)
            {
                throw new UnauthorizedApiException("Google account email is not verified");
            }

            return new ExternalIdentity(payload.Subject, payload.Email, payload.Name);
        }
        catch (InvalidJwtException ex)
        {
            throw new UnauthorizedApiException("Invalid Google ID token", new { reason = ex.Message });
        }
    }
}
