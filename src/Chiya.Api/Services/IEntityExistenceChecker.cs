namespace Chiya.Api.Services;

/// <summary>
/// Validates a polymorphic <c>TargetId</c> (Like/Report) against a real row of the claimed
/// type — there's no DB FK for these by design, so this is the only integrity check.
/// </summary>
public interface IEntityExistenceChecker
{
    Task<bool> ReviewExistsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> CommentExistsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> PlaceExistsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>True when the review exists and the caller may see it: public, their own, or by someone they follow.</summary>
    Task<bool> ReviewVisibleToAsync(Guid id, Guid callerId, CancellationToken cancellationToken = default);

    /// <summary>A comment is visible exactly when its parent review is.</summary>
    Task<bool> CommentVisibleToAsync(Guid id, Guid callerId, CancellationToken cancellationToken = default);

    /// <summary>True when the list exists and is public or owned by the caller.</summary>
    Task<bool> ListVisibleToAsync(Guid id, Guid callerId, CancellationToken cancellationToken = default);

    Task<bool> UserExistsAsync(Guid id, CancellationToken cancellationToken = default);
}
