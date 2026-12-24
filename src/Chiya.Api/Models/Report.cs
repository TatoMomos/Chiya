namespace Chiya.Api.Models;

public enum ReportTargetType
{
    Review,
    Comment,
    Place,
    User,
}

public enum ReportReason
{
    Spam,
    Fake,
    Offensive,
    Defamatory,
    Other,
}

public enum ReportStatus
{
    Pending,
    Actioned,
    Dismissed,
}

// Moderation: any review, comment, place, or user can be flagged (backend-spec §4.10). Required
// before public launch given defamation/liability exposure from unmoderated UGC about real places.
public class Report
{
    public Guid Id { get; set; }
    public Guid ReportedById { get; set; }
    public User ReportedBy { get; set; } = null!;
    public ReportTargetType TargetType { get; set; }
    public Guid TargetId { get; set; }
    public ReportReason Reason { get; set; }
    public string? Details { get; set; }
    public ReportStatus Status { get; set; } = ReportStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; }
}
