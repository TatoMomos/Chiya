using System.ComponentModel.DataAnnotations;
using Chiya.Api.Dtos.Common;

namespace Chiya.Api.Dtos.Lists;

public record CreateListRequest(
    [Required, MaxLength(200)] string Name,
    string? Description,
    string? CoverImage,
    bool IsPublic = true);

public record UpdateListRequest([MinLength(1), MaxLength(200)] string? Name, string? Description, string? CoverImage, bool? IsPublic);

public record FoodListPlaceRefDto(Guid PlaceId, string Name, string? PhotoUrl);

public record FoodListDetailDto(
    Guid Id, UserRefDto CreatedBy, string Name, string? Description, string? CoverImage,
    bool IsPublic, int TotalLikes, IReadOnlyList<FoodListPlaceRefDto> Places);

public record FoodListSummaryDto(
    Guid Id, UserRefDto CreatedBy, string Name, string? Description, string? CoverImage,
    bool IsPublic, int TotalLikes, int PlaceCount);

public record ListPlacesResponseDto(Guid ListId, IReadOnlyList<Guid> PlaceIds);
