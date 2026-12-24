using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Chiya.Api.Exceptions;
using Chiya.Api.Options;
using Microsoft.Extensions.Options;

namespace Chiya.Api.Services;

/// <summary>HttpClient-based implementation of the Places API (New) "Get Place" endpoint.</summary>
public class GooglePlacesClient(HttpClient httpClient, IOptions<GoogleOptions> options) : IGooglePlacesClient
{
    public async Task<GooglePlaceDetails?> GetPlaceDetailsAsync(string externalId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(options.Value.ApiKey))
        {
            throw new UpstreamApiException("Google Places API key is not configured");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://places.googleapis.com/v1/places/{externalId}");
        request.Headers.Add("X-Goog-Api-Key", options.Value.ApiKey);
        request.Headers.Add("X-Goog-FieldMask", "displayName,formattedAddress,photos,regularOpeningHours,rating");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new UpstreamApiException("Google Places API request failed", new { status = (int)response.StatusCode });
        }

        var payload = await response.Content.ReadFromJsonAsync<PlaceDetailsResponse>(cancellationToken)
            ?? throw new UpstreamApiException("Google Places API returned an empty response");

        return new GooglePlaceDetails(
            Name: payload.DisplayName?.Text ?? string.Empty,
            Address: payload.FormattedAddress,
            Photos: payload.Photos?.Select(p => p.Name).ToList() ?? [],
            OpeningHoursDescription: payload.RegularOpeningHours?.WeekdayDescriptions,
            Rating: payload.Rating);
    }

    private record PlaceDetailsResponse(
        [property: JsonPropertyName("displayName")] LocalizedText? DisplayName,
        [property: JsonPropertyName("formattedAddress")] string? FormattedAddress,
        [property: JsonPropertyName("photos")] IReadOnlyList<Photo>? Photos,
        [property: JsonPropertyName("regularOpeningHours")] OpeningHours? RegularOpeningHours,
        [property: JsonPropertyName("rating")] double? Rating);

    private record LocalizedText([property: JsonPropertyName("text")] string Text);

    private record Photo([property: JsonPropertyName("name")] string Name);

    private record OpeningHours([property: JsonPropertyName("weekdayDescriptions")] IReadOnlyList<string>? WeekdayDescriptions);
}
