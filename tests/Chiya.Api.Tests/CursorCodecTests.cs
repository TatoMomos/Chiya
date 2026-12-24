using Chiya.Api.Exceptions;
using Chiya.Api.Pagination;

namespace Chiya.Api.Tests;

public class CursorCodecTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 8, 3, 10, 30, 15, 123, TimeSpan.Zero);

    [Fact]
    public void Round_trips_a_date_and_time()
    {
        var cursor = CursorCodec.Encode("2026-08-03", CreatedAt.ToString("O"));

        Assert.Equal((new DateOnly(2026, 8, 3), CreatedAt), CursorCodec.DecodeDateAndCreatedAt(cursor));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void No_cursor_means_the_first_page(string? cursor)
    {
        Assert.Null(CursorCodec.DecodeDateAndCreatedAt(cursor));
        Assert.Null(CursorCodec.DecodeCreatedAt(cursor));
    }

    [Fact]
    public void Converts_other_time_zones_to_utc()
    {
        var kathmandu = CreatedAt.ToOffset(new TimeSpan(5, 45, 0));

        var decoded = CursorCodec.DecodeCreatedAt(CursorCodec.Encode(kathmandu.ToString("O")));

        Assert.Equal(TimeSpan.Zero, decoded!.Value.Offset);
        Assert.Equal(CreatedAt, decoded);
    }

    public static TheoryData<string> Malformed =>
    [
        "not base64!",
        CursorCodec.Encode("x", "y"),
        CursorCodec.Encode("2026-08-03", "yesterday"),
        CursorCodec.Encode("a", "b", "c"),
    ];

    [Theory]
    [MemberData(nameof(Malformed))]
    public void Malformed_cursors_are_validation_errors(string cursor)
    {
        Assert.Throws<ValidationApiException>(() => CursorCodec.DecodeDateAndCreatedAt(cursor));
        Assert.Throws<ValidationApiException>(() => CursorCodec.DecodeCreatedAt(cursor));
    }
}
