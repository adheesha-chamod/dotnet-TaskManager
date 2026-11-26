using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TaskManagerApi.Exceptions;

namespace TaskManagerApi.ErrorHandling;

/// <summary>
/// Single place that turns exceptions into ProblemDetails responses (the equivalent of a Spring @ControllerAdvice).
/// Known exceptions map to their HTTP status; anything else becomes a generic 500 that never leaks internals.
/// </summary>
/// <remarks>
/// Business exceptions such as not-found are logged where they are thrown, so this handler does not log them again.
/// It logs only unexpected exceptions, which have no throw site of their own.
/// </remarks>
public class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            // The title and type are filled in by ASP.NET from the status code (for example 404 -> "Not Found").
            IHasHttpStatus e => new ProblemDetails { Status = (int)e.StatusCode, Detail = exception.Message },
            _ => UnexpectedProblem(httpContext, exception)
        };

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem
        });
    }

    private ProblemDetails UnexpectedProblem(HttpContext httpContext, Exception exception)
    {
        // The exception handler middleware does not log exceptions that an IExceptionHandler handles, so log here.
        logger.LogError(
            exception,
            "Unhandled exception for {Method} {Path}",
            httpContext.Request.Method,
            httpContext.Request.Path);

        return Problem(
            StatusCodes.Status500InternalServerError,
            "An unexpected error occurred",
            "Please try again later or contact support with the trace id.");
    }

    private static ProblemDetails Problem(int status, string title, string detail)
    {
        return new ProblemDetails { Status = status, Title = title, Detail = detail };
    }
}
