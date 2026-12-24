namespace Chiya.Api.Models;

public enum LikeTargetType
{
    Review,
    Comment,
    List,
    Place,
}

// One polymorphic table for likes across every likeable entity, instead of a separate embedded
// array per entity type (backend-spec §4.6). TargetId is not a typed FK — the application layer
// is responsible for validating it against a real row of TargetType before insert.
public class Like
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public LikeTargetType TargetType { get; set; }
    public Guid TargetId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
