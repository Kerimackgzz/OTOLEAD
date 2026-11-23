using Microsoft.Extensions.Configuration;

namespace LeadDiscovery.Infrastructure;

internal static class RuntimeEnvironment
{
    /// <summary>
    /// True in the Testing environment. Tests must never reach a live LLM or search API, even when a key happens to be
    /// set in the developer's environment, so live providers are disabled there.
    /// </summary>
    public static bool IsTesting(IConfiguration configuration) =>
        string.Equals(configuration["environment"], "Testing", StringComparison.OrdinalIgnoreCase)
        || string.Equals(configuration["ASPNETCORE_ENVIRONMENT"], "Testing", StringComparison.OrdinalIgnoreCase);
}
