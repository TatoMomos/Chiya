using System.Text.Json;
using Chiya.Api.Dtos.Common;
using Chiya.Api.Exceptions;

namespace Chiya.Api.Middleware;

/// <summary>
/// Single place that turns exceptions into the api-reference.md §1 error envelope.
/// Registered first in the pipeline so it wraps everything downstream.
/// </summary>
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ApiException ex)
        {
            context.Response.StatusCode = ex.StatusCode;
            await WriteAsync(context, new ErrorResponse(ex.ErrorCode, ex.Message, ex.Details));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception processing {Method} {Path}", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await WriteAsync(context, new ErrorResponse("INTERNAL_ERROR", "An unexpected error occurred."));
        }
    }

    private static Task WriteAsync(HttpContext context, ErrorResponse response)
    {
        context.Response.ContentType = "application/json";
        return context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}
