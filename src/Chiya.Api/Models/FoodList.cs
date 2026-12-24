namespace Chiya.Api.Models;

// Maps to backend-spec §4.8's "List" entity; named FoodList here to avoid colliding with
// System.Collections.Generic.List<T>. PlaceIds is kept as an embedded ordered array (Postgres
// uuid[]) rather than a join table — it's owned by one list, realistically bounded in size, and
// doesn't point back at anything that also references it, meeting the §2 exception criteria.
public class FoodList
{
    public Guid Id { get; set; }
    public Guid CreatedById { get; set; }
    public User CreatedBy { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<Guid> PlaceIds { get; set; } = [];
    public string? CoverImage { get; set; }
    public bool IsPublic { get; set; } = true;
    public int TotalLikes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
