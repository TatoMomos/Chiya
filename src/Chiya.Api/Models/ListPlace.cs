namespace Chiya.Api.Models;

public class ListPlace
{
    public Guid ListId { get; set; }
    public FoodList List { get; set; } = null!;
    public string PlaceId { get; set; } = string.Empty;
    public Place Place { get; set; } = null!;
    public DateTimeOffset AddedAt { get; set; }
}
