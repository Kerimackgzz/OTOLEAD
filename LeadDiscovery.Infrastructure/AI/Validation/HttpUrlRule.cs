namespace LeadDiscovery.Infrastructure.AI.Validation;

/// <summary>
/// v1 <c>sourceUrl</c> kuralı: yalnızca mutlak <c>http</c>/<c>https</c> bağlantısı. Kimlik bilgisi içeren
/// (<c>https://kullanici:parola@host</c>) bağlantılar sızıntı riski nedeniyle de reddedilir.
/// </summary>
public static class HttpUrlRule
{
    public static bool IsAllowed(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return false;

        return (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && uri.UserInfo.Length == 0
            && uri.Host.Length > 0;
    }
}
