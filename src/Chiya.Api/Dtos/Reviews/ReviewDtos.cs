using System.ComponentModel.DataAnnotations;
using Chiya.Api.Dtos.Common;

namespace Chiya.Api.Dtos.Reviews;

public record ReviewDto(
    Guid Id, UserRefDto CreatedBy, PlaceRefDto Place, decimal Rating, DateOnly Date,
    bool IsARevisit, string? ReviewMessage, string? RecommendedItems, IReadOnlyList<TagRefDto> Tags,
    bool SharePublicly, int TotalLikes, int TotalComments, bool IsLikedByMe, DateTimeOffset CreatedAt);

public record CreateReviewRequest(
    [Required] Guid PlaceId,
    [Range(typeof(decimal), "0.0", "5.0")] decimal Rating,
    DateOnly Date,
    bool IsARevisit,
    string? ReviewMessage,
    string? RecommendedItems,
    List<Guid>? TagIds,
    bool SharePublicly = true);

public record UpdateReviewRequest(
    [Range(typeof(decimal), "0.0", "5.0")] decimal? Rating,
    DateOnly? Date,
    bool? IsARevisit,
    string? ReviewMessage,
    string? RecommendedItems,
    List<Guid>? TagIds,
    bool? SharePublicly);
