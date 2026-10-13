using System.Text.Json.Serialization;

namespace LeadDiscovery.Application.Abstractions.AI.Analysis;

/// <summary>
/// API v1 <c>AnalysisCriterion</c> (docs/api-contracts/v1.md §3.2). JSON anahtarları değişmez snake_case
/// İngilizce'dir; yeni kriter eklemek sözleşme değişikliğidir. Sıra, şema ve fixture'larla aynıdır.
/// </summary>
public enum AnalysisCriterion
{
    [JsonStringEnumMemberName("purchase_intent")]
    PurchaseIntent,

    [JsonStringEnumMemberName("need_signal")]
    NeedSignal,

    [JsonStringEnumMemberName("product_fit")]
    ProductFit,

    [JsonStringEnumMemberName("customer_fit")]
    CustomerFit,

    [JsonStringEnumMemberName("decision_authority")]
    DecisionAuthority,

    [JsonStringEnumMemberName("price_fit")]
    PriceFit,

    [JsonStringEnumMemberName("interest_fit")]
    InterestFit,

    [JsonStringEnumMemberName("activity")]
    Activity,

    [JsonStringEnumMemberName("purchase_timing")]
    PurchaseTiming
}
