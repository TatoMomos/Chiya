namespace Chiya.Api.Models;

public class User
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public string? Bio { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public List<Review> Reviews { get; set; } = [];
    public List<FoodList> FoodLists { get; set; } = [];
}
