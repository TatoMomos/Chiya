using Chiya.Api.Data;
using Chiya.Api.Dtos.Tags;
using Chiya.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chiya.Api.Controllers;

[ApiController]
[Route("v1/tags")]
[Authorize]
public class TagsController(ChiyaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<TagsResponseDto>> GetTags(
        [FromQuery] TagCategory? category, [FromQuery] TagAppliesTo? appliesTo, CancellationToken cancellationToken)
    {
        var query = db.Tags.AsQueryable();

        if (category is not null)
        {
            query = query.Where(t => t.Category == category);
        }

        if (appliesTo is not null)
        {
            query = query.Where(t => t.AppliesTo == appliesTo || t.AppliesTo == TagAppliesTo.Both);
        }

        var tags = await query.OrderBy(t => t.Label).ToListAsync(cancellationToken);
        return Ok(new TagsResponseDto(tags.Select(t => new TagDto(t.Id, t.Label, t.Category, t.AppliesTo)).ToList()));
    }
}
