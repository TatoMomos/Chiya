using Chiya.Api.Models;

namespace Chiya.Api.Dtos.Likes;

public record LikeRequest(LikeTargetType TargetType, Guid TargetId);

public record LikeResponseDto(LikeTargetType TargetType, Guid TargetId, int TotalLikes, bool IsLikedByMe);
