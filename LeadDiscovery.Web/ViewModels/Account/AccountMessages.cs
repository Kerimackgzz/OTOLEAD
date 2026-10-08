namespace LeadDiscovery.Web.ViewModels.Account;

/// <summary>
/// Giriş ve kayıt ekranlarının Türkçe metinleri (tek kaynak). Controller bunları model durumuna ekler;
/// ham Identity hata açıklamaları (İngilizce) kullanıcıya gösterilmez.
/// </summary>
public static class AccountMessages
{
    /// <summary>
    /// Parola ilkesi <c>Infrastructure/DependencyInjection.cs</c> ayarlarından türetilmiştir
    /// (<c>RequiredLength = 10</c>, <c>RequireNonAlphanumeric = true</c>, diğer Identity varsayılanları açık).
    /// Ayar değişirse yalnızca bu bölüm güncellenir.
    /// </summary>
    public const int MinPasswordLength = 10;

    public const int MaxPasswordLength = 128;

    public const string PasswordRequirements =
        "En az 10 karakter olmalı; büyük harf, küçük harf, rakam ve özel karakter (örneğin ! ? . -) içermeli.";

    /// <summary>Hesabın var olup olmadığını belli etmez.</summary>
    public const string InvalidCredentials = "E-posta veya parola hatalı.";

    public const string LockedOut = "Çok fazla başarısız deneme yapıldı. Lütfen birkaç dakika sonra yeniden deneyin.";

    /// <summary>Bilinmeyen veya hesabın varlığını açığa çıkarabilecek kayıt hatalarında kullanılan tarafsız metin.</summary>
    public const string RegistrationFailed = "Kayıt tamamlanamadı. Bilgilerinizi kontrol edip yeniden deneyin.";

    private const string EmailNotAccepted = "Bu e-posta adresiyle kayıt tamamlanamadı. Adresi kontrol edin veya farklı bir adres deneyin.";

    /// <summary>
    /// <c>IdentityError.Code</c> değerini Türkçe metne çevirir. Bilinmeyen kodlar tarafsız metne düşer;
    /// <c>DuplicateEmail</c>/<c>DuplicateUserName</c> hesabın kayıtlı olduğunu doğrulamaz.
    /// </summary>
    public static string FromIdentityCode(string? code) => code switch
    {
        "DuplicateEmail" or "DuplicateUserName" => EmailNotAccepted,
        "InvalidEmail" or "InvalidUserName" => "Geçerli bir e-posta adresi yazın.",
        "PasswordTooShort" => $"Parola en az {MinPasswordLength} karakter olmalı.",
        "PasswordRequiresDigit" => "Parola en az bir rakam içermeli.",
        "PasswordRequiresLower" => "Parola en az bir küçük harf içermeli.",
        "PasswordRequiresUpper" => "Parola en az bir büyük harf içermeli.",
        "PasswordRequiresNonAlphanumeric" => "Parola en az bir özel karakter (örneğin ! ? . -) içermeli.",
        "PasswordRequiresUniqueChars" => "Parola daha farklı karakterler içermeli.",
        _ => RegistrationFailed
    };
}
