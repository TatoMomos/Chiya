namespace Chiya.Api.Services;

public interface ITextSanitizer
{
    /// <summary>Trims, enforces <paramref name="maxLength"/> on the raw input, then HTML-encodes before storage.</summary>
    string Sanitize(string input, int maxLength);
}
