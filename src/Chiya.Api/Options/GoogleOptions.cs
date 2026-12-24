namespace Chiya.Api.Options;

public class GoogleOptions
{
    public const string SectionName = "Google";

    /// <summary>OAuth client ID — validated as the `aud` claim on incoming Google ID tokens.</summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>Places API key. Unused this pass — reserved for the live enrichment seam (<c>IGooglePlacesClient</c>).</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>"Powered by Google" attribution mark, required wherever Google-sourced place data is shown (CLAUDE.md constraint #2).</summary>
    public string AttributionLogoUrl { get; set; } = "https://developers.google.com/static/maps/documentation/images/google_on_non_white.png";
}
