using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Web.Errors;

public static class ApiModelState
{
    public static IActionResult CreateResponse(ActionContext context)
    {
        var errors = context.ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(
                entry => NormalizeKey(entry.Key),
                entry => entry.Value!.Errors
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "The supplied value is invalid."
                        : error.ErrorMessage)
                    .ToArray(),
                StringComparer.Ordinal);

        return new BadRequestObjectResult(new ValidationProblemDetails(errors)
        {
            Type = "urn:leaddiscovery:problem:validation",
            Title = "One or more validation errors occurred.",
            Status = StatusCodes.Status400BadRequest,
            Instance = context.HttpContext.Request.Path,
            Extensions = { ["traceId"] = context.HttpContext.TraceIdentifier }
        });
    }

    private static string NormalizeKey(string key)
    {
        var normalized = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        var separator = normalized.IndexOf('.');
        if (separator >= 0 && normalized[..separator].Equals("request", StringComparison.OrdinalIgnoreCase))
            normalized = normalized[(separator + 1)..];
        if (normalized.Length == 0)
            return "request";
        return char.ToLowerInvariant(normalized[0]) + normalized[1..];
    }
}
