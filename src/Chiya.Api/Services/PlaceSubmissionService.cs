using Chiya.Api.Data;
using Chiya.Api.Dtos.Common;
using Chiya.Api.Dtos.Places;
using Chiya.Api.Exceptions;
using Chiya.Api.Models;
using Chiya.Api.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace Chiya.Api.Services;

public class PlaceSubmissionService(ChiyaDbContext db, IOptions<PlacesOptions> options) : IPlaceSubmissionService
{
    private readonly PlacesOptions _options = options.Value;
    private static readonly GeometryFactory GeometryFactory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);

    public async Task<CreatePlaceResponseDto> CreateAsync(Guid submitterId, CreatePlaceRequest request, CancellationToken cancellationToken = default)
    {
        var duplicate = await FindLikelyDuplicateAsync(request.Name, request.Location.Lat, request.Location.Lng, cancellationToken);
        if (duplicate is not null)
        {
            throw new ConflictApiException("A similar place already exists nearby", new { candidate = duplicate });
        }

        var place = new Place
        {
            Name = request.Name,
            Category = request.Category,
            Geom = GeometryFactory.CreatePoint(new Coordinate(request.Location.Lng, request.Location.Lat)),
            Address = request.Address,
            PriceRange = request.PriceRange,
            Source = PlaceSource.UserSubmitted,
            Status = PlaceStatus.Pending,
            SubmittedBy = submitterId,
        };
        db.Places.Add(place);

        var submission = new PlaceSubmission
        {
            Place = place,
            SubmittedById = submitterId,
            Confirmations = [],
            Status = PlaceStatus.Pending,
        };
        db.PlaceSubmissions.Add(submission);

        await db.SaveChangesAsync(cancellationToken);

        return new CreatePlaceResponseDto(
            place.Id, place.Name, place.Category, new LocationDto(place.Latitude, place.Longitude),
            place.PriceRange, place.Source, place.Status,
            new PlaceSubmissionRefDto(submission.Id, submission.Confirmations.Count));
    }

    public async Task<ConfirmPlaceResponseDto> ConfirmAsync(Guid placeId, Guid userId, CancellationToken cancellationToken = default)
    {
        var submission = await db.PlaceSubmissions.FirstOrDefaultAsync(s => s.PlaceId == placeId, cancellationToken)
            ?? throw new NotFoundApiException("No pending submission found for this place");

        if (submission.SubmittedById == userId)
        {
            throw new ForbiddenApiException("You can't confirm a place you submitted");
        }

        if (submission.Status != PlaceStatus.Pending || submission.Confirmations.Contains(userId))
        {
            return new ConfirmPlaceResponseDto(placeId, submission.Confirmations.Count, submission.Status);
        }

        submission.Confirmations = [.. submission.Confirmations, userId];

        if (submission.Confirmations.Count >= _options.ConfirmationThreshold)
        {
            submission.Status = PlaceStatus.Verified;
            var place = await db.Places.FirstAsync(p => p.Id == placeId, cancellationToken);
            place.Status = PlaceStatus.Verified;
        }

        await db.SaveChangesAsync(cancellationToken);

        return new ConfirmPlaceResponseDto(placeId, submission.Confirmations.Count, submission.Status);
    }

    private async Task<DuplicateCandidateDto?> FindLikelyDuplicateAsync(string name, double lat, double lng, CancellationToken cancellationToken)
    {
        var candidates = await db.Places.FromSqlInterpolated($@"
            SELECT * FROM ""Places""
            WHERE ""Status"" != 'Rejected'
              AND ST_DWithin(
                    ""Geom""::geography,
                    ST_SetSRID(ST_MakePoint({lng}, {lat}), 4326)::geography,
                    {_options.DedupGeoPrefilterMeters})
        ").ToListAsync(cancellationToken);

        DuplicateCandidateDto? best = null;
        var bestSimilarity = -1.0;
        var bestDistance = double.MaxValue;

        foreach (var candidate in candidates)
        {
            var distance = HaversineMeters(lat, lng, candidate.Latitude, candidate.Longitude);
            if (distance > _options.DedupConfirmDistanceMeters)
            {
                continue;
            }

            var similarity = NameSimilarity(name, candidate.Name);
            if (similarity < _options.DedupNameSimilarityThreshold)
            {
                continue;
            }

            if (similarity > bestSimilarity || (similarity == bestSimilarity && distance < bestDistance))
            {
                bestSimilarity = similarity;
                bestDistance = distance;
                best = new DuplicateCandidateDto(candidate.Id, candidate.Name, (int)Math.Round(distance));
            }
        }

        return best;
    }

    private static double HaversineMeters(double lat1, double lng1, double lat2, double lng2)
    {
        const double earthRadiusMeters = 6_371_000;
        var dLat = DegreesToRadians(lat2 - lat1);
        var dLng = DegreesToRadians(lng2 - lng1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(DegreesToRadians(lat1)) * Math.Cos(DegreesToRadians(lat2))
            * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return earthRadiusMeters * c;
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180;

    /// <summary>Normalized Levenshtein ratio: 1.0 = identical, 0.0 = nothing in common.</summary>
    private static double NameSimilarity(string a, string b)
    {
        var normalizedA = Normalize(a);
        var normalizedB = Normalize(b);
        if (normalizedA.Length == 0 && normalizedB.Length == 0)
        {
            return 1.0;
        }

        var distance = LevenshteinDistance(normalizedA, normalizedB);
        var maxLength = Math.Max(normalizedA.Length, normalizedB.Length);
        return maxLength == 0 ? 1.0 : 1.0 - (double)distance / maxLength;
    }

    private static string Normalize(string input) =>
        new([.. input.ToLowerInvariant().Where(char.IsLetterOrDigit)]);

    private static int LevenshteinDistance(string a, string b)
    {
        var costs = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            costs[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            costs[0] = i;
            var previousDiagonal = i - 1;
            for (var j = 1; j <= b.Length; j++)
            {
                var previousDiagonalSave = costs[j];
                costs[j] = a[i - 1] == b[j - 1]
                    ? previousDiagonal
                    : 1 + Math.Min(previousDiagonal, Math.Min(costs[j], costs[j - 1]));
                previousDiagonal = previousDiagonalSave;
            }
        }

        return costs[b.Length];
    }
}
