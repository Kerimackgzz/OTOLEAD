using LeadDiscovery.Web.ViewModels.Adapters;

namespace LeadDiscovery.Web.ViewModels.Leads;

/// <summary>
/// Lead ekranında kullanıcıya gösterilen güvenli hata metinleri. Sunucunun <c>detail</c> alanı, istisna iletisi ve yığın izi
/// ASLA gösterilmez (v1 §12); metin yalnızca <c>type</c>/durum koduna göre buradan gelir.
/// </summary>
public static class LeadProblemMessages
{
    public const string Unauthorized = "Oturumunuz sona ermiş olabilir. Lütfen yeniden giriş yapın.";
    public const string Forbidden = "Bu adaylara erişim izniniz yok.";
    public const string NotFound = "Aday bulunamadı. Silinmiş olabilir ya da bu hesapta görünmüyor.";
    public const string Invalid = "İstek geçersiz. Filtreleri değiştirip yeniden deneyin.";
    public const string Conflict = "İşlem şu anda tamamlanamadı. Sayfayı yenileyip yeniden deneyin.";
    public const string Unavailable = "Adaylar şu anda yüklenemedi. Biraz sonra yeniden deneyin.";
    public const string DetailUnavailable = "Seçilen adayın ayrıntıları şu anda gösterilemiyor. Biraz sonra yeniden deneyin.";

    public static string For(ProblemKind kind) => kind switch
    {
        ProblemKind.Unauthorized => Unauthorized,
        ProblemKind.Forbidden => Forbidden,
        ProblemKind.NotFound => NotFound,
        ProblemKind.Validation => Invalid,
        ProblemKind.IcpVersionConflict => Conflict,
        _ => Unavailable
    };

    /// <summary>Sağ panel parçası için HTTP durum kodu (JavaScript yalnızca <c>ok</c> değerine bakar).</summary>
    public static int StatusFor(ProblemKind kind) => kind switch
    {
        ProblemKind.Unauthorized => 401,
        ProblemKind.Forbidden => 403,
        ProblemKind.NotFound => 404,
        ProblemKind.Validation => 400,
        ProblemKind.IcpVersionConflict => 409,
        _ => 503
    };
}
