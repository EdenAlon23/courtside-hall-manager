using Courtside.Core.Exceptions;
using Courtside.Services.Validation;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Courtside.Api.Infrastructure;

/// <summary>
/// Turns exceptions into RFC 9457 Problem Details. Domain exceptions map to 4xx with their message;
/// anything else is a 500 with a generic title, so stack traces and internals never leak.
/// </summary>
internal sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            RequestValidationException => (StatusCodes.Status400BadRequest, exception.Message),
            AuthenticationFailedException => (StatusCodes.Status401Unauthorized, exception.Message),
            ForbiddenException => (StatusCodes.Status403Forbidden, exception.Message),
            NotFoundException => (StatusCodes.Status404NotFound, exception.Message),
            ConflictException or BookingConflictException or ConcurrencyConflictException => (StatusCodes.Status409Conflict, ServerText.Localize(exception.Message)),
            AccountLockedException => (StatusCodes.Status423Locked, exception.Message),
            AiQuotaExceededException => (StatusCodes.Status429TooManyRequests, exception.Message),
            AiUnavailableException => (StatusCodes.Status503ServiceUnavailable, exception.Message),
            // Kestrel's own request errors (body over the 30 MB limit -> 413, malformed request -> 400) keep their status.
            BadHttpRequestException badRequest => (badRequest.StatusCode, "The request could not be processed."),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred."),
        };

        if (status == StatusCodes.Status500InternalServerError)
        {
            LogUnhandled(logger, exception, httpContext.TraceIdentifier);
        }

        var problem = new ProblemDetails { Status = status, Title = title };
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;
        if (exception is RequestValidationException validation)
        {
            // Fixed texts are translated here; messages with values are already translated where they are built.
            problem.Extensions["errors"] = validation.Errors.ToDictionary(e => e.Key, e => e.Value.Select(ServerText.Localize).ToArray());
        }
        if (exception is BookingConflictException bookingConflict)
        {
            // Stable machine-readable type so the client can show "taken" + the suggested alternatives.
            problem.Type = "https://courtside-hall-manager.vercel.app/problems/booking-conflict";
            problem.Extensions["conflicts"] = bookingConflict.Conflicts;
            problem.Extensions["alternatives"] = bookingConflict.Alternatives;
        }
        if (exception is AiUnavailableException or AiQuotaExceededException)
        {
            // The client keeps the regular form available and shows a short note instead of an error page.
            problem.Type = exception is AiQuotaExceededException
                ? "https://courtside-hall-manager.vercel.app/problems/ai-quota"
                : "https://courtside-hall-manager.vercel.app/problems/ai-unavailable";
        }
        if (exception is AccountLockedException locked)
        {
            problem.Extensions["lockedUntil"] = locked.Until;
        }

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem,
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception (traceId {TraceId})")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string traceId);
}
