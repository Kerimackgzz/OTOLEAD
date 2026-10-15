using LeadDiscovery.Application.Common.Exceptions;
using Microsoft.AspNetCore.Diagnostics;

namespace LeadDiscovery.Web.Errors;

public sealed class ApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (!httpContext.Request.Path.StartsWithSegments("/api/v1"))
            return false;

        IResult result = exception switch
        {
            RequestValidationException validation => Results.ValidationProblem(
                validation.Errors,
                type: "urn:leaddiscovery:problem:validation",
                title: "One or more validation errors occurred.",
                statusCode: StatusCodes.Status400BadRequest,
                instance: httpContext.Request.Path,
                extensions: Trace(httpContext)),
            ResourceNotFoundException => Results.Problem(
                type: "urn:leaddiscovery:problem:not-found",
                title: "Resource not found",
                statusCode: StatusCodes.Status404NotFound,
                detail: "The requested resource was not found.",
                instance: httpContext.Request.Path,
                extensions: Trace(httpContext)),
            IcpVersionConflictException => Results.Problem(
                type: "urn:leaddiscovery:problem:icp-version-conflict",
                title: "ICP proposal changed",
                statusCode: StatusCodes.Status409Conflict,
                detail: "The ICP proposal is no longer current. Reload it before approving.",
                instance: httpContext.Request.Path,
                extensions: Trace(httpContext)),
            PersistenceConflictException => Results.Problem(
                type: "urn:leaddiscovery:problem:conflict",
                title: "Conflicting change",
                statusCode: StatusCodes.Status409Conflict,
                detail: "The resource changed concurrently. Reload it and try again.",
                instance: httpContext.Request.Path,
                extensions: Trace(httpContext)),
            ServiceUnavailableException => Results.Problem(
                type: "urn:leaddiscovery:problem:service-unavailable",
                title: "Service unavailable",
                statusCode: StatusCodes.Status503ServiceUnavailable,
                detail: "The requested capability is not available.",
                instance: httpContext.Request.Path,
                extensions: Trace(httpContext)),
            _ => Results.Problem(
                type: "urn:leaddiscovery:problem:internal-server-error",
                title: "An unexpected error occurred",
                statusCode: StatusCodes.Status500InternalServerError,
                detail: "The request could not be completed.",
                instance: httpContext.Request.Path,
                extensions: Trace(httpContext))
        };

        await result.ExecuteAsync(httpContext);
        return true;
    }

    private static Dictionary<string, object?> Trace(HttpContext context) =>
        new(StringComparer.Ordinal) { ["traceId"] = context.TraceIdentifier };
}
