using Chiya.Api.Data;
using Chiya.Api.Dtos.Reports;
using Chiya.Api.Exceptions;
using Chiya.Api.Extensions;
using Chiya.Api.Models;
using Chiya.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chiya.Api.Controllers;

[ApiController]
[Route("v1/reports")]
[Authorize]
public class ReportsController(ChiyaDbContext db, IEntityExistenceChecker existenceChecker) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ReportResponseDto>> Create(CreateReportRequest request, CancellationToken cancellationToken)
    {
        var exists = request.TargetType switch
        {
            ReportTargetType.Review => await existenceChecker.ReviewExistsAsync(request.TargetId, cancellationToken),
            ReportTargetType.Comment => await existenceChecker.CommentExistsAsync(request.TargetId, cancellationToken),
            ReportTargetType.Place => await existenceChecker.PlaceExistsAsync(request.TargetId, cancellationToken),
            ReportTargetType.User => await existenceChecker.UserExistsAsync(request.TargetId, cancellationToken),
            _ => false,
        };

        if (!exists)
        {
            throw new NotFoundApiException("Report target not found");
        }

        var report = new Report
        {
            ReportedById = User.GetUserId(),
            TargetType = request.TargetType,
            TargetId = request.TargetId,
            Reason = request.Reason,
            Details = request.Details,
        };
        db.Reports.Add(report);
        await db.SaveChangesAsync(cancellationToken);

        // No public GET /reports exists (moderation queue is an internal admin tool per api-reference.md §12),
        // so there's no location URI to point CreatedAtAction at.
        return StatusCode(StatusCodes.Status201Created, new ReportResponseDto(report.Id, report.Status, report.CreatedAt));
    }
}
