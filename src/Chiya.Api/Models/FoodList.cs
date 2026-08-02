namespace Chiya.Api.Models;

public class FoodList
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? CoverUrl { get; set; }

    public List<ListPlace> ListPlaces { get; set; } = [];
}
