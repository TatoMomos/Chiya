using System.Globalization;
using System.Text;
using Chiya.Api.Exceptions;

namespace Chiya.Api.Pagination;

/// <summary>
/// Keyset-pagination cursor: base64url of caller-chosen parts joined by a separator that won't
/// appear in normal data. Callers apply <c>ORDER BY</c> on the same fields (descending or
/// ascending, whichever the endpoint documents) plus a matching "past this row" predicate, and
/// fetch <c>limit + 1</c> rows to detect whether a next page exists.
/// </summary>
public static class CursorCodec
{
    private const char Separator = '\u001F'; // ASCII Unit Separator — won't collide with real field data

    public static string Encode(params string[] parts) =>
        Base64UrlEncode(Encoding.UTF8.GetBytes(string.Join(Separator, parts)));

    /// <summary>Returns an empty array when <paramref name="cursor"/> is null/empty (first page).</summary>
    public static string[] Decode(string? cursor)
    {
        if (string.IsNullOrEmpty(cursor))
        {
            return [];
        }

        try
        {
            return Encoding.UTF8.GetString(Base64UrlDecode(cursor)).Split(Separator);
        }
        catch (FormatException)
        {
            throw InvalidCursor();
        }
    }

    /// <summary>Decodes a (date, createdAt) cursor. Null for the first page; a 400 for anything malformed.</summary>
    public static (DateOnly Date, DateTimeOffset CreatedAt)? DecodeDateAndCreatedAt(string? cursor)
    {
        var parts = Decode(cursor);
        if (parts.Length == 0)
        {
            return null;
        }

        if (parts.Length == 2
            && DateOnly.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return (date, ParseTimestamp(parts[1]));
        }

        throw InvalidCursor();
    }

    /// <summary>Decodes a createdAt-only cursor. Null for the first page; a 400 for anything malformed.</summary>
    public static DateTimeOffset? DecodeCreatedAt(string? cursor)
    {
        var parts = Decode(cursor);
        return parts.Length switch
        {
            0 => null,
            1 => ParseTimestamp(parts[0]),
            _ => throw InvalidCursor(),
        };
    }

    // Npgsql only accepts UTC values for timestamptz parameters, hence ToUniversalTime().
    private static DateTimeOffset ParseTimestamp(string value) =>
        DateTimeOffset.TryParseExact(value, "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out var timestamp)
            ? timestamp.ToUniversalTime()
            : throw InvalidCursor();

    private static ValidationApiException InvalidCursor() => new("Invalid cursor", new { field = "cursor" });

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded += new string('=', (4 - padded.Length % 4) % 4);
        return Convert.FromBase64String(padded);
    }
}
