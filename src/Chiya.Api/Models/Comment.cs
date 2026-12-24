namespace Chiya.Api.Models;

// A comment on a review — its own table specifically so Review doesn't need an embedded,
// unbounded comment array (backend-spec §2, §4.4).
public class Comment
{
    public Guid Id { get; set; }
    public Guid ReviewId { get; set; }
    public Review Review { get; set; } = null!;
    public Guid CreatedById { get; set; }
    public User CreatedBy { get; set; } = null!;
    public string Text { get; set; } = string.Empty;
    public int TotalLikes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
