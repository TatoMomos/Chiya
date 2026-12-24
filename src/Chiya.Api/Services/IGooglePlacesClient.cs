namespace Chiya.Api.Services;

public record GooglePlaceDetails(
    string Name,
    string? Address,
    IReadOnlyList<string> Photos,
    IReadOnlyList<string>? OpeningHoursDescription,
    double? Rating);

/// <summary>
/// Live Google Places enrichment seam. Per CLAUDE.md's Google-sourced caching rule, results
/// from this client must never be persisted (name/address/photos/hours are fetched live on
/// every request) — only <c>Place.Id</c>/<c>ExternalId</c>/<c>Geom</c> may be stored.
/// Not called by any controller this pass (local-DB-only search/detail); wired via DI so a
/// later pass can plug it in without touching this interface.
/// </summary>
public interface IGooglePlacesClient
{
    Task<GooglePlaceDetails?> GetPlaceDetailsAsync(string externalId, CancellationToken cancellationToken = default);
}
