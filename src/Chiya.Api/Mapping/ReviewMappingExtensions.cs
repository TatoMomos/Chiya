using Chiya.Api.Dtos.Common;
using Chiya.Api.Dtos.Reviews;
using Chiya.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Chiya.Api.Mapping;

public static class ReviewMappingExtensions
{
    public static IQueryable<Review> WithDetails(this IQueryable<Review> query) =>
        query.Include(r => r.CreatedBy)
            .Include(r => r.Place)
            .Include(r => r.Tags).ThenInclude(rt => rt.Tag);

    public static ReviewDto ToDto(this Review review, bool isLikedByMe) => new(
        review.Id,
        new UserRefDto(review.CreatedBy.Id, review.CreatedBy.Username, review.CreatedBy.ProfilePicture),
        new PlaceRefDto(review.Place.Id, review.Place.Name),
        review.Rating,
        review.Date,
        review.IsARevisit,
        review.ReviewMessage,
        review.RecommendedItems,
        review.Tags.Select(rt => new TagRefDto(rt.Tag.Id, rt.Tag.Label)).ToList(),
        review.SharePublicly,
        review.TotalLikes,
        review.TotalComments,
        isLikedByMe,
        review.CreatedAt);
}
