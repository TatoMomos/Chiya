using System.ComponentModel.DataAnnotations;
using Chiya.Api.Dtos.Common;
using Chiya.Api.Models;

namespace Chiya.Api.Dtos.Places;

public record CreatePlaceRequest([Required, MaxLength(200)] string Name, PlaceCategory Category, [Required] LocationDto Location, string? Address, PriceRange? PriceRange);

public record PlaceSubmissionRefDto(Guid Id, int ConfirmationsCount);

public record CreatePlaceResponseDto(
    Guid Id, string Name, PlaceCategory Category, LocationDto Location,
    PriceRange? PriceRange, PlaceSource Source, PlaceStatus Status, PlaceSubmissionRefDto Submission);

public record DuplicateCandidateDto(Guid Id, string Name, int DistanceMeters);

public record ConfirmPlaceResponseDto(Guid PlaceId, int ConfirmationsCount, PlaceStatus Status);

public record PlaceSearchResultDto(
    Guid Id, string? ExternalId, string Name, PlaceCategory Category, LocationDto Location,
    PriceRange? PriceRange, PlaceSource Source, PlaceStatus Status,
    decimal AggregateRating, int TotalReviews, AttributionDto? Attribution);

public record PlaceDetailDto(
    Guid Id, string? ExternalId, string Name, PlaceCategory Category, LocationDto Location,
    string? Address, PriceRange? PriceRange, PlaceSource Source, PlaceStatus Status,
    IReadOnlyList<string>? Photos, IReadOnlyDictionary<string, string>? Hours,
    IReadOnlyList<TagRefDto> CuisineTags, decimal AggregateRating, int TotalReviews,
    IReadOnlyList<UserRefDto> FriendsWhoVisited, int ListsFeaturingCount, AttributionDto? Attribution);
