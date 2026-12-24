namespace Chiya.Api.Models;

// A Visit (Letterboxd's "log") is a Review with ReviewMessage empty — no separate Visit table,
// per backend-spec §4.2. TotalLikes/TotalComments are denormalized counters kept in sync
// transactionally with the Like/Comment tables, not sources of truth themselves.
public class Review
{
    public Guid Id { get; set; }
    public Guid CreatedById { get; set; }
    public User CreatedBy { get; set; } = null!;
    public Guid PlaceId { get; set; }
    public Place Place { get; set; } = null!;
    public decimal Rating { get; set; }
    public DateOnly Date { get; set; }
    public bool IsARevisit { get; set; }
    public string? ReviewMessage { get; set; }
    public string? RecommendedItems { get; set; }
    public bool SharePublicly { get; set; } = true;
    public int TotalLikes { get; set; }
    public int TotalComments { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<ReviewTag> Tags { get; set; } = [];
    public List<Comment> Comments { get; set; } = [];
}
