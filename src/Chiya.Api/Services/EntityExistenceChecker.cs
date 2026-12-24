using Chiya.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Chiya.Api.Services;

public class EntityExistenceChecker(ChiyaDbContext db) : IEntityExistenceChecker
{
    public Task<bool> ReviewExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Reviews.AnyAsync(r => r.Id == id, cancellationToken);

    public Task<bool> CommentExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Comments.AnyAsync(c => c.Id == id, cancellationToken);

    public Task<bool> PlaceExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Places.AnyAsync(p => p.Id == id, cancellationToken);

    public Task<bool> ReviewVisibleToAsync(Guid id, Guid callerId, CancellationToken cancellationToken = default) =>
        db.Reviews.AnyAsync(r => r.Id == id
            && (r.SharePublicly || r.CreatedById == callerId
                || db.Follows.Any(f => f.FollowerId == callerId && f.FollowingId == r.CreatedById)), cancellationToken);

    public Task<bool> CommentVisibleToAsync(Guid id, Guid callerId, CancellationToken cancellationToken = default) =>
        db.Comments.AnyAsync(c => c.Id == id
            && (c.Review.SharePublicly || c.Review.CreatedById == callerId
                || db.Follows.Any(f => f.FollowerId == callerId && f.FollowingId == c.Review.CreatedById)), cancellationToken);

    public Task<bool> ListVisibleToAsync(Guid id, Guid callerId, CancellationToken cancellationToken = default) =>
        db.FoodLists.AnyAsync(l => l.Id == id && (l.IsPublic || l.CreatedById == callerId), cancellationToken);

    public Task<bool> UserExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Profiles.AnyAsync(u => u.Id == id, cancellationToken);
}
