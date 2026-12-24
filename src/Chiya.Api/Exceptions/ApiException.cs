namespace Chiya.Api.Exceptions;

/// <summary>
/// Base for exceptions that map directly to the api-reference.md §1 error envelope
/// (<c>{"error","message","details"}</c>). Thrown from controllers/services and caught
/// once by <see cref="Chiya.Api.Middleware.ExceptionHandlingMiddleware"/>.
/// </summary>
public abstract class ApiException(int statusCode, string errorCode, string message, object? details = null)
    : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string ErrorCode { get; } = errorCode;
    public object? Details { get; } = details;
}

public sealed class NotFoundApiException(string message = "Resource not found", object? details = null)
    : ApiException(StatusCodes.Status404NotFound, "NOT_FOUND", message, details);

public sealed class ForbiddenApiException(string message = "You do not have permission to perform this action", object? details = null)
    : ApiException(StatusCodes.Status403Forbidden, "FORBIDDEN", message, details);

public sealed class ConflictApiException(string message, object? details = null)
    : ApiException(StatusCodes.Status409Conflict, "CONFLICT", message, details);

public sealed class ValidationApiException(string message, object? details = null)
    : ApiException(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message, details);

public sealed class UnauthorizedApiException(string message = "Authentication required", object? details = null)
    : ApiException(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", message, details);

public sealed class UpstreamApiException(string message = "An upstream service failed", object? details = null)
    : ApiException(StatusCodes.Status502BadGateway, "UPSTREAM_ERROR", message, details);
