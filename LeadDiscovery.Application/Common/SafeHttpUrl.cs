namespace LeadDiscovery.Application.Common;

public static class SafeHttpUrl
{
    public const int MaxLength = 2048;

    /// <summary>Absolute http/https URL without embedded credentials; <c>null</c> is allowed.</summary>
    public static bool IsValidOrNull(string? value)
    {
        if (value is null)
            return true;
        if (value.Length > MaxLength
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
        {
            return false;
        }

        return string.IsNullOrEmpty(uri.UserInfo) && !string.IsNullOrEmpty(uri.Host);
    }
}
