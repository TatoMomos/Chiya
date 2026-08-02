namespace Chiya.Api.Models;

public class Like
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid ReviewId { get; set; }
    public Review Review { get; set; } = null!;
}
