namespace Chiya.Api.Dtos.Common;

public record ErrorResponse(string Error, string Message, object? Details = null);
