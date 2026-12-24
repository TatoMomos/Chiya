using System.Net;
using Chiya.Api.Exceptions;

namespace Chiya.Api.Services;

/// <summary>
/// Plain-text fields (review/comment text) shown in an Android TextView, not rendered HTML —
/// HtmlEncode here is defense-in-depth per CLAUDE.md's "sanitize server-side," not a
/// functional requirement today, so no heavier sanitizer library is justified.
/// </summary>
public class TextSanitizer : ITextSanitizer
{
    public string Sanitize(string input, int maxLength)
    {
        var trimmed = input.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ValidationApiException($"Text exceeds the {maxLength} character limit", new { maxLength });
        }

        return WebUtility.HtmlEncode(trimmed);
    }
}
