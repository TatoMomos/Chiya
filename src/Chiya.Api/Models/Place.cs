using System.ComponentModel.DataAnnotations.Schema;
using NetTopologySuite.Geometries;

namespace Chiya.Api.Models;

public enum PlaceSource
{
    Google,
    Osm,
    UserSubmitted,
}

public enum PlaceCategory
{
    Restaurant,
    Cafe,
    Bar,
    Bakery,
    StreetStall,
    FoodTruck,
    Other,
}

// $ / $$ / $$$ / $$$$
public enum PriceRange
{
    Budget,
    Moderate,
    Expensive,
    Luxury,
}

public enum PlaceStatus
{
    Pending,
    Verified,
    Rejected,
}

// Id is always an internal PK; ExternalId holds the source API's place_id (null for
// user-submitted places). For Source == Google, only Id/ExternalId/Geom are storable — Geom is
// cacheable for at most 30 days (see CoordinatesCachedAt); Name/Address/Photos must be fetched
// live at request time and never persisted here. See backend-spec §3.
public class Place
{
    public Guid Id { get; set; }
    public string? ExternalId { get; set; }
    public PlaceSource Source { get; set; }
    public string Name { get; set; } = string.Empty;
    public PlaceCategory Category { get; set; }
    public Point Geom { get; set; } = null!;
    public string? Address { get; set; }
    public PriceRange? PriceRange { get; set; }
    public List<string> Photos { get; set; } = [];
    public decimal AggregateRating { get; set; }
    public int TotalReviews { get; set; }
    public PlaceStatus Status { get; set; }
    public Guid? SubmittedBy { get; set; }
    public User? Submitter { get; set; }
    public DateTimeOffset? CoordinatesCachedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    [NotMapped]
    public double Latitude => Geom.Y;

    [NotMapped]
    public double Longitude => Geom.X;

    public List<Review> Reviews { get; set; } = [];
    public List<PlaceCuisineTag> CuisineTags { get; set; } = [];
}
