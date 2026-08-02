using NetTopologySuite.Geometries;

namespace Chiya.Api.Models;

public enum PlaceSource
{
    Google,
    Osm,
    UserSubmitted,
}

// Google-sourced records: only Id (place_id) is storable indefinitely; Geom must be refreshed/deleted within 30 days.
public class Place
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public Point Geom { get; set; } = null!;
    public int? PriceRange { get; set; }
    public PlaceSource Source { get; set; }
    public bool IsVerified { get; set; }
    public DateTimeOffset? LastSync { get; set; }

    public List<Review> Reviews { get; set; } = [];
    public List<ListPlace> ListPlaces { get; set; } = [];
}
