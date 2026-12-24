namespace Chiya.Api.Models;

// Tracks the verification workflow for user-submitted places — the history of confirmations
// behind Place.Status, and the mechanism for promotion (backend-spec §4.9). Confirmations is
// kept as an embedded array (Postgres uuid[]): bounded to a handful of entries before
// resolution, and owned entirely by this row, meeting the §2 exception criteria.
public class PlaceSubmission
{
    public Guid Id { get; set; }
    public Guid PlaceId { get; set; }
    public Place Place { get; set; } = null!;
    public Guid SubmittedById { get; set; }
    public User SubmittedBy { get; set; } = null!;
    public List<Guid> Confirmations { get; set; } = [];
    public PlaceStatus Status { get; set; }
    public Guid? ReviewedById { get; set; }
    public User? ReviewedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
