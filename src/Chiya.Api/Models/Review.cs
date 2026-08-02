namespace Chiya.Api.Models;

public class Review
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string PlaceId { get; set; } = string.Empty;
    public Place Place { get; set; } = null!;
    public decimal Rating { get; set; }
    public string? Comment { get; set; }
    public List<string> Tags { get; set; } = [];
    public bool IsPublic { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }

    public List<Like> Likes { get; set; } = [];
}
