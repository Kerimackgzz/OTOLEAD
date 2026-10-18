using LeadDiscovery.Web.ViewModels.Adapters;

namespace LeadDiscovery.Web.ViewModels.Leads;

public enum ResearchStartOutcome
{
    /// <summary>202: iş <c>Queued</c> başladı; <see cref="ResearchStartResult.JobId"/> doludur.</summary>
    Started,

    /// <summary>409: kampanya/ICP durumu çakışıyor.</summary>
    Conflict,

    /// <summary>400 veya önkoşul (ICP onaylı değil, kaynak yok): kullanıcıya düzeltilebilir güvenli metin.</summary>
    Invalid,

    /// <summary>5xx / servis kullanılamıyor.</summary>
    Unavailable
}

/// <param name="Message">Kullanıcıya gösterilecek GÜVENLİ Türkçe metin; sunucunun metni hiçbir zaman buraya girmez.</param>
/// <param name="Reference">Destek için başvuru kodu (<c>traceId</c>).</param>
public sealed record ResearchStartResult(ResearchStartOutcome Outcome, string? JobId = null, string? Message = null, string? Reference = null)
{
    public bool Succeeded => Outcome == ResearchStartOutcome.Started;
}

/// <summary>Araştırma işi durum özeti (v1 §7.2). Hata metni sunucudan değil, <c>error.code</c>'dan türetilir.</summary>
public sealed record ResearchStatusViewModel(
    string JobId,
    string StatusKey,
    string StatusLabel,
    int? Progress,
    string SourcesText,
    string? ErrorText,
    bool Retryable,
    bool IsActive,
    bool IsMock);

/// <summary>Araştırma başlatma ekranındaki sabit Türkçe metinler.</summary>
public static class ResearchMessages
{
    public const string IcpNotApproved = "Araştırmayı başlatmak için önce ICP kriterlerini onaylayın.";
    public const string Invalid = "Araştırma başlatılamadı. Seçili kaynakları ve ICP kriterlerini kontrol edin.";
    public const string Conflict = "Kampanya durumu değişmiş. Sayfayı yenileyip yeniden deneyin.";
    public const string Unavailable = "Araştırma şu anda başlatılamıyor. Biraz sonra yeniden deneyin.";
    public const string Started = "Araştırma başlatıldı.";
    public const string StatusUnavailable = "Araştırma durumu şu anda okunamıyor.";

    public static string Status(string? value) => value switch
    {
        "Queued" => "Sırada",
        "Running" => "Çalışıyor",
        "Completed" => "Tamamlandı",
        "Failed" => "Başarısız",
        "Blocked" => "Engellendi",
        "Cancelled" => "İptal edildi",
        null or "" => "—",
        _ => value
    };

    /// <summary>v1 §7.2 <c>ResearchJobError.code</c> → güvenli Türkçe açıklama. Bilinmeyen kod genel metne düşer.</summary>
    public static string Error(string? code) => code switch
    {
        "SourceUnavailable" => "Seçili kaynak şu anda kullanılamıyor.",
        "PermissionDenied" => "Seçili kaynak için izin yok.",
        "RateLimited" => "Kaynak istek sınırına ulaşıldı.",
        "Timeout" => "Kaynak zamanında yanıt vermedi.",
        "TransientProviderFailure" => "Kaynakta geçici bir sorun oluştu.",
        "InvalidProviderResponse" => "Kaynaktan geçersiz yanıt alındı.",
        "Cancelled" => "Araştırma iptal edildi.",
        _ => "Araştırma tamamlanamadı."
    };

    public static ResearchStatusViewModel ToStatus(ResearchJobDto job) => new(
        job.Id,
        job.Status,
        Status(job.Status),
        job.Progress,
        string.Join(", ", job.Sources.Select(source => Common.ViewText.SourceType(source, job.IsMock && source == "Mock"))),
        job.Error is null ? null : Error(job.Error.Code),
        job.Error?.Retryable ?? false,
        job.Status is "Queued" or "Running",
        job.IsMock);
}
