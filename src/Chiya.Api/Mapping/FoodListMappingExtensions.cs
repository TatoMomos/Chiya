using Chiya.Api.Dtos.Common;
using Chiya.Api.Dtos.Lists;
using Chiya.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Chiya.Api.Mapping;

public static class FoodListMappingExtensions
{
    public static IQueryable<FoodList> WithCreatedBy(this IQueryable<FoodList> query) =>
        query.Include(l => l.CreatedBy);

    public static FoodListSummaryDto ToSummaryDto(this FoodList list) => new(
        list.Id,
        new UserRefDto(list.CreatedBy.Id, list.CreatedBy.Username, list.CreatedBy.ProfilePicture),
        list.Name,
        list.Description,
        list.CoverImage,
        list.IsPublic,
        list.TotalLikes,
        list.PlaceIds.Count);
}
