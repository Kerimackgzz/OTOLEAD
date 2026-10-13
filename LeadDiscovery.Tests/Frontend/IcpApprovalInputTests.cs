using System.ComponentModel.DataAnnotations;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Icp;

namespace LeadDiscovery.Tests.Frontend;

public class IcpApprovalInputTests
{
    private const string Version = "pv_7pQ4nH1mW6x";

    private static IcpApprovalInput Valid() => new() { ProposalId = DemoIds.FintechProposal, ProposalVersion = Version, NegativeKeywords = "trading" };

    private static List<ValidationResult> Validate(IcpApprovalInput input)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(input, new ValidationContext(input), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void Proposal_id_and_the_opaque_version_are_required()
    {
        var results = Validate(new IcpApprovalInput { NegativeKeywords = "trading" });

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(IcpApprovalInput.ProposalId)));
        Assert.Contains(results, r => r.MemberNames.Contains(nameof(IcpApprovalInput.ProposalVersion)));
    }

    [Fact]
    public void Approving_with_no_criteria_at_all_is_rejected()
    {
        var results = Validate(new IcpApprovalInput { ProposalId = DemoIds.FintechProposal, ProposalVersion = Version });

        Assert.Contains(results, r => r.ErrorMessage!.Contains("en az bir kriter"));
    }

    [Fact]
    public void A_single_criterion_is_enough()
    {
        Assert.Empty(Validate(Valid()));
    }

    [Fact]
    public void Too_long_value_is_reported_on_that_section()
    {
        var input = Valid();
        input.Industries = new string('x', 81);

        Assert.Contains(Validate(input), r => r.MemberNames.Contains(nameof(IcpApprovalInput.Industries)));
    }

    [Theory]
    [InlineData("GB", true)]
    [InlineData("gb", true)]                // büyük/küçük harf kabul edilir, gönderimde büyütülür
    [InlineData("GB\nDE", true)]
    [InlineData("Britain", false)]
    [InlineData("İngiltere", false)]
    [InlineData("G1", false)]
    [InlineData("ZZ", false)]
    public void Countries_must_be_iso_alpha_2_codes(string value, bool valid)
    {
        var input = Valid();
        input.Countries = value;

        var results = Validate(input);

        Assert.Equal(valid, results.All(r => !r.MemberNames.Contains(nameof(IcpApprovalInput.Countries))));
        if (!valid) Assert.Contains(results, r => r.ErrorMessage!.Contains("ISO ülke kodu"));
    }

    [Fact]
    public void A_tampered_non_guid_proposal_id_is_rejected()
    {
        var input = Valid();
        input.ProposalId = "not-a-guid";

        Assert.Contains(Validate(input), r => r.MemberNames.Contains(nameof(IcpApprovalInput.ProposalId)));
    }

    [Fact]
    public void Unknown_platforms_are_rejected_and_known_ones_pass()
    {
        var input = Valid();
        input.PlatformSuggestions = ["LinkedIn", "Reddit (örnek)"];
        Assert.Contains(Validate(input), r => r.MemberNames.Contains(nameof(IcpApprovalInput.PlatformSuggestions)));

        input.PlatformSuggestions = ["LinkedIn", "Mock"];
        Assert.Empty(Validate(input));
    }

    [Fact]
    public void ToProfile_maps_all_eleven_arrays_and_never_sends_null()
    {
        var input = new IcpApprovalInput
        {
            ProposalId = "p",
            ProposalVersion = "v",
            Segments = "s",
            Countries = "gb\nde\nGB",
            Industries = "i",
            SubIndustries = "si",
            CompanySizes = "51-200",
            JobTitles = "j",
            Interests = "in",
            PositiveKeywords = "p1\np2",
            NegativeKeywords = "n",
            NeedSignals = "ihtiyaç",
            PlatformSuggestions = ["LinkedIn", "LinkedIn", "Reddit"]
        };

        var profile = input.ToProfile();

        Assert.Equal(new[] { "s" }, profile.Segments);
        Assert.Equal(new[] { "GB", "DE" }, profile.Countries);              // büyütülür ve tekilleştirilir
        Assert.Equal(new[] { "i" }, profile.Industries);
        Assert.Equal(new[] { "si" }, profile.SubIndustries);
        Assert.Equal(new[] { "51-200" }, profile.CompanySizes);
        Assert.Equal(new[] { "j" }, profile.JobTitles);
        Assert.Equal(new[] { "in" }, profile.Interests);
        Assert.Equal(new[] { "p1", "p2" }, profile.PositiveKeywords);
        Assert.Equal(new[] { "n" }, profile.NegativeKeywords);
        Assert.Equal(new[] { "ihtiyaç" }, profile.NeedSignals);
        Assert.Equal(new[] { "LinkedIn", "Reddit" }, profile.PlatformSuggestions);
    }

    [Fact]
    public void An_untouched_form_still_produces_a_full_profile_of_empty_arrays()
    {
        var profile = new IcpApprovalInput().ToProfile();

        foreach (var property in typeof(IcpProfileDto).GetProperties())
        {
            var array = Assert.IsAssignableFrom<IReadOnlyList<string>>(property.GetValue(profile));
            Assert.Empty(array);          // boş dizi "bilerek boş" demektir; eksik alan olmaz
        }
    }

    [Fact]
    public void ToRequest_echoes_the_opaque_tokens_unchanged_and_carries_no_user_edits()
    {
        var input = Valid();
        input.ProposalVersion = "pv_/+==Ünİ cödé";             // opak: arayüz ayrıştırmaz, kırpmaz, dönüştürmez

        var request = input.ToRequest();

        Assert.Equal(DemoIds.FintechProposal, request.ProposalId);
        Assert.Equal("pv_/+==Ünİ cödé", request.ProposalVersion);
        Assert.Equal(new[] { "ProposalId", "ProposalVersion", "Profile" }, typeof(ApproveIcpRequestDto).GetProperties().Select(p => p.Name));
        Assert.Null(typeof(ApproveIcpRequestDto).GetProperty("UserEdits"));
    }

    [Fact]
    public void Every_section_definition_has_a_matching_input_property_and_the_platforms_cover_the_eleventh_array()
    {
        var input = new IcpApprovalInput();
        foreach (var section in IcpSections.All)
        {
            Assert.NotNull(typeof(IcpApprovalInput).GetProperty(section.Key));
            Assert.Null(input.ValueOf(section.Key));   // boş formda değerler null
        }

        Assert.Equal(10, IcpSections.All.Count);
        Assert.Equal(IcpSections.All.Count, IcpSections.All.Select(s => s.Key).Distinct().Count());
        Assert.NotNull(typeof(IcpApprovalInput).GetProperty(IcpSections.PlatformKey));
        // 10 metin bölümü + mecralar = profilin on bir dizisi
        Assert.Equal(typeof(IcpProfileDto).GetProperties().Length, IcpSections.All.Count + 1);
    }
}
