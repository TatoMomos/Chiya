namespace Chiya.Api.Models;

// Join table backing Place.cuisineTags (backend-spec §4.3).
public class PlaceCuisineTag
{
    public Guid PlaceId { get; set; }
    public Place Place { get; set; } = null!;
    public Guid TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}
