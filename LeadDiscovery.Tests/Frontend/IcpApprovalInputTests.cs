using System.ComponentModel.DataAnnotations;
using LeadDiscovery.Web.ViewModels.Icp;

namespace LeadDiscovery.Tests.Frontend;

public class IcpApprovalInputTests
{
    private static List<ValidationResult> Validate(IcpApprovalInput input)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(input, new ValidationContext(input), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void Approving_with_no_criteria_at_all_is_rejected()
    {
        var results = Validate(new IcpApprovalInput { ProposalId = "icp-1" });

        Assert.Contains(results, r => r.ErrorMessage!.Contains("en az bir kriter"));
    }

    [Fact]
    public void A_single_criterion_is_enough()
    {
        Assert.Empty(Validate(new IcpApprovalInput { ProposalId = "icp-1", NegativeKeywords = "trading" }));
    }

    [Fact]
    public void Too_long_value_is_reported_on_that_section()
    {
        var results = Validate(new IcpApprovalInput { ProposalId = "icp-1", Industries = new string('x', 81) });

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(IcpApprovalInput.Industries)));
    }

    [Fact]
    public void ToCriteria_maps_every_section()
    {
        var input = new IcpApprovalInput
        {
            ProposalId = "p",
            Segments = "s",
            Countries = "c",
            Industries = "i",
            SubIndustries = "si",
            CompanySizes = "cs",
            JobTitles = "j",
            Interests = "in",
            PositiveKeywords = "p1\np2",
            NegativeKeywords = "n"
        };

        var c = input.ToCriteria();

        Assert.Equal(new[] { "s" }, c.Segments);
        Assert.Equal(new[] { "c" }, c.Countries);
        Assert.Equal(new[] { "i" }, c.Industries);
        Assert.Equal(new[] { "si" }, c.SubIndustries);
        Assert.Equal(new[] { "cs" }, c.CompanySizes);
        Assert.Equal(new[] { "j" }, c.JobTitles);
        Assert.Equal(new[] { "in" }, c.Interests);
        Assert.Equal(new[] { "p1", "p2" }, c.PositiveKeywords);
        Assert.Equal(new[] { "n" }, c.NegativeKeywords);
    }

    [Fact]
    public void Every_section_definition_has_a_matching_input_property()
    {
        var input = new IcpApprovalInput();
        foreach (var section in IcpSections.All)
        {
            Assert.NotNull(typeof(IcpApprovalInput).GetProperty(section.Key));
            Assert.Null(input.ValueOf(section.Key));   // boş formda değerler null
        }

        Assert.Equal(9, IcpSections.All.Count);
        Assert.Equal(IcpSections.All.Count, IcpSections.All.Select(s => s.Key).Distinct().Count());
    }
}
