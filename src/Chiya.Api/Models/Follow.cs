namespace Chiya.Api.Models;

// The social graph edge — replaces embedded followers/following arrays on User (backend-spec §2, §4.5).
public class Follow
{
    public Guid Id { get; set; }
    public Guid FollowerId { get; set; }
    public User Follower { get; set; } = null!;
    public Guid FollowingId { get; set; }
    public User Following { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
}
