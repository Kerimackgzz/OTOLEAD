using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Common;

namespace LeadDiscovery.Tests.Frontend;

/// <summary>v1 enum değerlerinin Türkçe etiketleri. Bilinmeyen değerler ham gösterilir; uydurma anlam üretilmez.</summary>
public class ViewTextV1Tests
{
    [Theory]
    [InlineData("Draft", "Taslak")]
    [InlineData("Active", "Aktif")]
    [InlineData("Paused", "Duraklatıldı")]
    [InlineData("Completed", "Tamamlandı")]
    [InlineData("Archived", "Arşivlendi")]
    [InlineData(null, "—")]
    [InlineData("Future", "Future")]
    public void Campaign_status_labels(string? value, string expected) => Assert.Equal(expected, ViewText.CampaignStatus(value));

    [Theory]
    [InlineData("None", "ICP yok")]
    [InlineData("Proposed", "ICP onay bekliyor")]
    [InlineData("Approved", "ICP onaylandı")]
    [InlineData("Weird", "Weird")]
    public void Icp_summary_labels(string value, string expected) => Assert.Equal(expected, ViewText.IcpSummary(value));

    [Theory]
    [InlineData("Active", "Approved", 12, "ResultsReady", "Sonuçlar hazır")]
    [InlineData("Draft", "Approved", 0, "IcpApproved", "ICP onaylandı")]
    [InlineData("Draft", "Proposed", 0, "IcpDraft", "ICP onay bekliyor")]
    [InlineData("Draft", "None", 0, "Draft", "Taslak")]
    [InlineData("Paused", "Approved", 12, "Paused", "Duraklatıldı")]          // yaşam döngüsü durumu ilerlemeden önce gelir
    [InlineData("Archived", "Proposed", 0, "Archived", "Arşivlendi")]
    [InlineData("Completed", "Approved", 3, "Completed", "Tamamlandı")]
    public void Campaign_pill_prefers_lifecycle_states_then_progress(string status, string icp, int leads, string key, string label) =>
        Assert.Equal((key, label), ViewText.CampaignPill(status, icp, leads));

    [Theory]
    [InlineData("GB", "İngiltere")]
    [InlineData("DE", "Almanya")]
    [InlineData("TR", "Türkiye")]
    [InlineData("ZZ", "ZZ")]               // listede olmayan kod ham gösterilir
    [InlineData(null, "—")]
    public void Country_codes_are_shown_by_name_when_known(string? code, string expected) => Assert.Equal(expected, ViewText.Country(code));

    [Fact]
    public void Country_options_are_unique_iso_alpha_2_codes()
    {
        Assert.All(ViewText.CountryOptions, o => Assert.Matches("^[A-Z]{2}$", o.Code));
        Assert.Equal(ViewText.CountryOptions.Count, ViewText.CountryOptions.Select(o => o.Code).Distinct().Count());
    }

    [Theory]
    [InlineData("LinkedIn", false, "LinkedIn")]
    [InlineData("Reddit", false, "Reddit")]
    [InlineData("Reddit", true, "Reddit (örnek)")]            // örnek kayıt açıkça işaretlenir
    [InlineData("IndustryForum", true, "Sektör forumu (örnek)")]
    [InlineData("Mock", true, "Örnek kaynak")]               // Mock zaten örnektir; tekrar eklenmez
    [InlineData("CompanyWebsite", false, "Şirket web siteleri")]
    [InlineData("OtherPermitted", false, "Diğer izinli kaynaklar")]
    [InlineData("Telegram", false, "Telegram")]               // bilinmeyen: ham
    public void Source_type_labels(string value, bool isMock, string expected) => Assert.Equal(expected, ViewText.SourceType(value, isMock));

    [Fact]
    public void Every_contract_enum_value_has_a_non_raw_turkish_label_except_unknown_ones()
    {
        Assert.All(ContractEnums.CampaignStatus, v => Assert.NotEqual(v, ViewText.CampaignStatus(v)));
        Assert.All(ContractEnums.IcpStatusSummary, v => Assert.NotEqual(v, ViewText.IcpSummary(v)));
        Assert.All(ContractEnums.SourceType.Where(v => v is not ("LinkedIn" or "Reddit")), v => Assert.NotEqual(v, ViewText.SourceType(v)));
        Assert.All(ContractEnums.PrefilterDecision, v => Assert.NotEqual(v, ViewText.PrefilterDecision(v)));
        Assert.All(ContractEnums.AnalysisCriterion, v => Assert.NotEqual(v, ViewText.Criterion(v)));    // dokuz ölçütün hepsi etiketli
        Assert.All(ContractEnums.SalesModel, v => Assert.NotEqual("—", ViewText.SalesModel(v)));
    }

    [Theory]
    [InlineData("Unknown", "Niyet belirsiz")]
    [InlineData("High", "Yüksek niyet")]
    public void Intent_includes_the_v1_unknown_value(string value, string expected) => Assert.Equal(expected, ViewText.Intent(value));
}
