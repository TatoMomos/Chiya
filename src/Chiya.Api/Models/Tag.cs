namespace Chiya.Api.Models;

public enum TagCategory
{
    Dietary,
    Ambiance,
    Occasion,
    Cuisine,
}

public enum TagAppliesTo
{
    Review,
    Place,
    Both,
}

// A shared, curated vocabulary for review tags and place cuisine tags (backend-spec §4.7).
// Backend-managed reference data — seeded at launch, not user-generated.
public class Tag
{
    public Guid Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public TagCategory Category { get; set; }
    public TagAppliesTo AppliesTo { get; set; }

    public List<ReviewTag> ReviewTags { get; set; } = [];
    public List<PlaceCuisineTag> PlaceTags { get; set; } = [];
}
