using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Rems.SharedKernel.Exceptions;

namespace Rems.Api.ErrorHandling;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, code, title, detail, errors) = Map(exception);

        if (status >= 500)
        {
            logger.LogError(exception, "Unhandled exception on {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogWarning("Request failed ({Code}): {Message}", code, exception.Message);
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path,
            Type = $"https://httpstatuses.io/{status}"
        };

        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;
        if (errors is not null) problem.Extensions["errors"] = errors;

        httpContext.Response.StatusCode = status;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }

    private static (int Status, string Code, string Title, string Detail, object? Errors) Map(Exception exception) =>
        exception switch
        {
            RequestValidationException validation => (StatusCodes.Status400BadRequest, "validation.failed",
                "One or more validation errors occurred.", validation.Message, validation.Errors),

            NotFoundException notFound => (StatusCodes.Status404NotFound, notFound.Code, "Not found", notFound.Message, null),

            UnauthorizedException unauthorized => (StatusCodes.Status401Unauthorized, unauthorized.Code,
                "Authentication required", unauthorized.Message, null),

            ForbiddenException forbidden => (StatusCodes.Status403Forbidden, forbidden.Code, "Access denied",
                forbidden.Message, null),

            ConflictException conflict => (StatusCodes.Status409Conflict, conflict.Code, "Conflict", conflict.Message, null),

            DomainException domain => (StatusCodes.Status400BadRequest, domain.Code, "Business rule violated",
                domain.Message, null),

            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "unauthorized", "Authentication required",
                "Authentication is required.", null),

            _ => (StatusCodes.Status500InternalServerError, "server_error", "Unexpected error",
                "An unexpected error occurred. Use the trace id when contacting support.", null)
        };
}
