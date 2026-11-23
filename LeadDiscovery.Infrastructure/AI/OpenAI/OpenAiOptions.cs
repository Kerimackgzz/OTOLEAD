namespace LeadDiscovery.Infrastructure.AI.OpenAI;

/// <summary>
/// OpenAI ayarları (yapılandırma bölümü <see cref="SectionName"/>). <b>ApiKey asla appsettings dosyasına veya repoya
/// yazılmaz</b>: yerelde <c>dotnet user-secrets set "OpenAI:ApiKey" "..."</c>, sunucuda ortam değişkeni
/// <c>OpenAI__ApiKey</c> kullanılır. Anahtar yoksa uygulama mock sağlayıcıyla çalışır.
/// </summary>
public sealed class OpenAiOptions
{
    public const string SectionName = "OpenAI";

    public string? ApiKey { get; set; }

    /// <summary>Kullanılacak model adı. İstek <c>ModelHint</c> taşırsa o öncelik alır.</summary>
    public string Model { get; set; } = "gpt-4o-mini";

    /// <summary>API tabanı; Azure veya uyumlu bir geçit için değiştirilebilir. Sonunda "/" olmasa da olur.</summary>
    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";

    /// <summary>Tek HTTP isteği için üst süre (saniye). Aşılırsa <c>llm_timeout</c> olur.</summary>
    public int RequestTimeoutSeconds { get; set; } = 90;

    /// <summary>Bazı akıl yürütme modelleri <c>temperature</c> kabul etmez; true ise istekte gönderilmez.</summary>
    public bool OmitTemperature { get; set; }

    /// <summary>
    /// Süreç başına UTC günlük harcama sınırı (USD). Aşılınca sağlayıcıya gitmeden <c>llm_budget_exceeded</c>
    /// döner. Bellekte tutulur: uygulama yeniden başlarsa sayaç sıfırlanır; asıl güvence OpenAI hesabındaki limittir.
    /// 0 veya negatif = sınırsız (önerilmez).
    /// </summary>
    public decimal DailyBudgetUsd { get; set; } = 5m;

    /// <summary>Maliyet tahmini için 1 milyon girdi token'ı fiyatı (USD). Yalnızca tahmindir; faturanın yerini tutmaz.</summary>
    public decimal InputPricePerMillionUsd { get; set; } = 0.15m;

    /// <summary>Maliyet tahmini için 1 milyon çıktı token'ı fiyatı (USD).</summary>
    public decimal OutputPricePerMillionUsd { get; set; } = 0.60m;
}
