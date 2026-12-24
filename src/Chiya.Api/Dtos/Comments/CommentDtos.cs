using System.ComponentModel.DataAnnotations;
using Chiya.Api.Dtos.Common;

namespace Chiya.Api.Dtos.Comments;

public record CommentDto(Guid Id, Guid ReviewId, UserRefDto CreatedBy, string Text, int TotalLikes, bool IsLikedByMe, DateTimeOffset CreatedAt);

public record CreateCommentRequest([Required] string Text);

public record UpdateCommentRequest([Required] string Text);
