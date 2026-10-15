using Microsoft.AspNetCore.Diagnostics;

namespace LeadDiscovery.Web.Errors;

public static class ApiStatusCodePages
{
    public static Task WriteAsync(StatusCodeContext context)
    {
        var response = context.HttpContext.Response;
        if (!context.HttpContext.Request.Path.StartsWithSegments("/api/v1")
            || response.HasStarted
            || response.ContentLength is > 0)
        {
            return Task.CompletedTask;
        }

        var problem = response.StatusCode switch
        {
            StatusCodes.Status401Unauthorized => Results.Problem(
                type: "urn:leaddiscovery:problem:unauthorized",
                title: "Authentication required",
                statusCode: response.StatusCode,
                detail: "Authentication is required for this resource.",
                instance: context.HttpContext.Request.Path,
                extensions: Trace(context.HttpContext)),
            StatusCodes.Status403Forbidden => Results.Problem(
                type: "urn:leaddiscovery:problem:forbidden",
                title: "Access denied",
                statusCode: response.StatusCode,
                detail: "The current user is not allowed to perform this operation.",
                instance: context.HttpContext.Request.Path,
                extensions: Trace(context.HttpContext)),
            StatusCodes.Status404NotFound => Results.Problem(
                type: "urn:leaddiscovery:problem:not-found",
                title: "Resource not found",
                statusCode: response.StatusCode,
                detail: "The requested resource was not found.",
                instance: context.HttpContext.Request.Path,
                extensions: Trace(context.HttpContext)),
            _ => null
        };

        return problem?.ExecuteAsync(context.HttpContext) ?? Task.CompletedTask;
    }

    private static Dictionary<string, object?> Trace(HttpContext context) =>
        new(StringComparer.Ordinal) { ["traceId"] = context.TraceIdentifier };
}
