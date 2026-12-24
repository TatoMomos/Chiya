using Chiya.Api.Dtos.Places;

namespace Chiya.Api.Services;

public interface IPlaceSubmissionService
{
    /// <summary>Runs the name+geo-proximity dedup check before insert; throws <see cref="Exceptions.ConflictApiException"/> on a likely duplicate.</summary>
    Task<CreatePlaceResponseDto> CreateAsync(Guid submitterId, CreatePlaceRequest request, CancellationToken cancellationToken = default);

    Task<ConfirmPlaceResponseDto> ConfirmAsync(Guid placeId, Guid userId, CancellationToken cancellationToken = default);
}
