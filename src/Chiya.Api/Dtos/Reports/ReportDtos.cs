using System.ComponentModel.DataAnnotations;
using Chiya.Api.Models;

namespace Chiya.Api.Dtos.Reports;

public record CreateReportRequest(
    [Required] ReportTargetType TargetType,
    [Required] Guid TargetId,
    [Required] ReportReason Reason,
    [MaxLength(2000)] string? Details);

public record ReportResponseDto(Guid Id, ReportStatus Status, DateTimeOffset CreatedAt);
