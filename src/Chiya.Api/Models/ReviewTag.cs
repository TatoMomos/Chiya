namespace Chiya.Api.Models;

// Join table backing Review.tags (backend-spec §4.2).
public class ReviewTag
{
    public Guid ReviewId { get; set; }
    public Review Review { get; set; } = null!;
    public Guid TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}
