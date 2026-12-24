namespace Chiya.Api.Options;

public class PlacesOptions
{
    public const string SectionName = "Places";

    /// <summary>Radius for the SQL ST_DWithin pre-filter before in-memory dedup scoring.</summary>
    public double DedupGeoPrefilterMeters { get; set; } = 150;

    /// <summary>A candidate within this distance AND above the name-similarity threshold is treated as a duplicate.</summary>
    public double DedupConfirmDistanceMeters { get; set; } = 75;

    /// <summary>Normalized-name Levenshtein-ratio threshold (0-1) for the dedup check.</summary>
    public double DedupNameSimilarityThreshold { get; set; } = 0.6;

    /// <summary>Independent confirmations needed to auto-promote a pending PlaceSubmission to Verified.</summary>
    public int ConfirmationThreshold { get; set; } = 3;
}
