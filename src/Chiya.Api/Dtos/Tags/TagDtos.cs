using Chiya.Api.Models;

namespace Chiya.Api.Dtos.Tags;

public record TagDto(Guid Id, string Label, TagCategory Category, TagAppliesTo AppliesTo);

public record TagsResponseDto(IReadOnlyList<TagDto> Tags);
