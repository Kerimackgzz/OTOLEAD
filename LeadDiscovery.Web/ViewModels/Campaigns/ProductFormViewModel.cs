using System.ComponentModel.DataAnnotations;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Common;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Web.ViewModels.Campaigns;

/// <summary>
/// Ürün / hizmet + kampanya oluşturma ve düzenleme formu (Aşama 1).
/// Yalnızca ad, açıklama ve satış modeli zorunludur; diğer alanlar isteğe bağlıdır.
/// </summary>
public sealed class ProductFormViewModel
{
    public static readonly IReadOnlyList<string> CurrencyOptions = new[] { "GBP", "EUR", "USD", "TRY" };

    /// <summary>Düzenleme modunda dolu; oluşturmada null.</summary>
    public string? CampaignId { get; set; }

    /// <summary>Yalnızca oluşturmada kullanılır. Boş bırakılırsa kampanya adı olarak ürün adı kullanılır (v1: kampanya adı zorunludur).</summary>
    [StringLength(200, ErrorMessage = "Kampanya adı en fazla 200 karakter olabilir.")]
    public string? CampaignName { get; set; }

    [Required(ErrorMessage = "Ürün veya hizmet adını girin.")]
    [StringLength(200, ErrorMessage = "Ad en fazla 200 karakter olabilir.")]
    public string? Name { get; set; }

    [Required(ErrorMessage = "Ürünü kısaca açıklayın.")]
    [StringLength(4000, ErrorMessage = "Açıklama en fazla 4000 karakter olabilir.")]
    public string? Description { get; set; }

    [StringLength(2000, ErrorMessage = "Bu alan en fazla 2000 karakter olabilir.")]
    public string? SolvedProblem { get; set; }

    /// <summary>ISO 3166-1 alpha-2 kodu (örneğin GB); formda ad ile seçilir. Boş olabilir.</summary>
    [IsoCountryCode]
    public string? Country { get; set; }

    [StringLength(100, ErrorMessage = "Bölge adı en fazla 100 karakter olabilir.")]
    public string? Region { get; set; }

    [ModelBinder(typeof(InvariantDecimalModelBinder))]
    [Range(typeof(decimal), "0", "1000000000", ErrorMessage = "Fiyat 0 veya daha büyük olmalıdır.")]
    public decimal? MinPrice { get; set; }

    [ModelBinder(typeof(InvariantDecimalModelBinder))]
    [Range(typeof(decimal), "0", "1000000000", ErrorMessage = "Fiyat 0 veya daha büyük olmalıdır.")]
    [NotBelowMinPrice]
    public decimal? MaxPrice { get; set; }

    [IsoCurrencyCode]
    [CurrencyWhenPriced]
    public string? Currency { get; set; }

    [Required(ErrorMessage = "Satış modelini seçin.")]
    [RegularExpression("^(B2B|B2C)$", ErrorMessage = "Satış modeli B2B veya B2C olmalıdır.")]
    public string? SalesModel { get; set; }

    /// <summary>Hedeflenen sektörler; satır sonuyla ayrılmış (etiket düzenleyici alanı).</summary>
    [ListValues("Hedef sektörler")]
    public string? TargetIndustries { get; set; }

    [StringLength(4000, ErrorMessage = "Notlar en fazla 4000 karakter olabilir.")]
    public string? Notes { get; set; }

    /// <summary>Açıksa ICP önerisi (şimdilik ÖRNEK/mock) üretilir; kapalıysa filtreler manuel girilir.</summary>
    public bool UseIcpProposal { get; set; } = true;

    public bool IsEdit => !string.IsNullOrEmpty(CampaignId);

    /// <summary>v1 §4.1 yazma gövdesi: tüm alanlar mevcuttur; boş isteğe bağlı alanlar açıkça null gönderilir.</summary>
    public ProductWriteDto ToWriteDto() => new(
        Name: Name!.Trim(),
        Description: Description!.Trim(),
        SolvedProblem: Clean(SolvedProblem),
        Country: Clean(Country)?.ToUpperInvariant(),
        Region: Clean(Region),
        MinPrice: MinPrice,
        MaxPrice: MaxPrice,
        Currency: Clean(Currency)?.ToUpperInvariant(),
        SalesModel: SalesModel!,
        TargetIndustries: ListText.Split(TargetIndustries),
        Notes: Clean(Notes));

    /// <summary>Oluşturulacak kampanyanın adı: girilmişse o, yoksa ürün adı.</summary>
    public string EffectiveCampaignName => Clean(CampaignName) ?? Name!.Trim();

    public static ProductFormViewModel FromDto(string campaignId, ProductDto dto) => new()
    {
        CampaignId = campaignId,
        Name = dto.Name,
        Description = dto.Description,
        SolvedProblem = dto.SolvedProblem,
        Country = dto.Country,
        Region = dto.Region,
        MinPrice = dto.MinPrice,
        MaxPrice = dto.MaxPrice,
        Currency = dto.Currency,
        SalesModel = dto.SalesModel,
        TargetIndustries = ListText.Join(dto.TargetIndustries),
        Notes = dto.Notes
    };

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

// Çapraz alan kuralları alan düzeyinde tutulur: MVC, alan hatası varken IValidatableObject'i çalıştırmaz;
// bu yüzden kullanıcı tüm hataları tek gönderimde görsün diye öznitelik olarak yazıldı.

/// <summary>En yüksek fiyat, girildiyse en düşük fiyattan küçük olamaz.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class NotBelowMinPriceAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        var form = (ProductFormViewModel)context.ObjectInstance;
        return value is decimal max && form.MinPrice is decimal min && max < min
            ? new ValidationResult("En yüksek fiyat, en düşük fiyattan küçük olamaz.", new[] { context.MemberName! })
            : ValidationResult.Success;
    }
}

/// <summary>Bir fiyat girildiyse para birimi de seçilmelidir.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class CurrencyWhenPricedAttribute : ValidationAttribute
{
    public CurrencyWhenPricedAttribute() => ErrorMessage = "Fiyat girdiyseniz para birimini seçin.";

    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        var form = (ProductFormViewModel)context.ObjectInstance;
        var priced = form.MinPrice is not null || form.MaxPrice is not null;
        return priced && string.IsNullOrWhiteSpace(value as string)
            ? new ValidationResult(ErrorMessage, new[] { context.MemberName! })
            : ValidationResult.Success;
    }
}

/// <summary>Boş olmayan ülke kodu gerçek ISO 3166-1 alpha-2 kümesinde bulunmalıdır.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class IsoCountryCodeAttribute : ValidationAttribute
{
    public IsoCountryCodeAttribute() => ErrorMessage = "Listeden geçerli bir ülke seçin.";

    public override bool IsValid(object? value) => value is null or "" || ContractCodeSets.IsCountryCode(value as string);
}

/// <summary>Boş olmayan para birimi kodu gerçek ISO 4217 kümesinde bulunmalıdır.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class IsoCurrencyCodeAttribute : ValidationAttribute
{
    public IsoCurrencyCodeAttribute() => ErrorMessage = "Listeden geçerli bir para birimi seçin.";

    public override bool IsValid(object? value) => value is null or "" || ContractCodeSets.IsCurrencyCode(value as string);
}

/// <summary>Etiket düzenleyici alanı: değer sayısı ve uzunluğu sınırlı.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class ListValuesAttribute : ValidationAttribute
{
    private readonly string _label;
    public ListValuesAttribute(string label) => _label = label;

    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        var error = ListText.Validate(value as string, _label);
        return error is null ? ValidationResult.Success : new ValidationResult(error, new[] { context.MemberName! });
    }
}
