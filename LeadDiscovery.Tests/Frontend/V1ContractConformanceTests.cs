using System.Text.Json;
using System.Text.RegularExpressions;
using LeadDiscovery.Web.ViewModels.Adapters;

namespace LeadDiscovery.Tests.Frontend;

/// <summary>
/// Arayüzün DTO yansımasını (ContractDtos.cs) <c>docs/api-contracts/v1.md</c> ile karşılaştırır. Sözleşme değişirse (v1.md §15 kırıcı değişiklik)
/// bu testler düşer ve DTO/mapper güncellemesi zorunlu hale gelir; sessiz sapma olmaz.
/// Kapsam: Sprint 1'de arayüzün kullandığı DTO'lar. ResearchJob ve rezerve uçlar henüz kullanılmadığı için yansıtılmamıştır.
/// </summary>
public sealed partial class V1ContractConformanceTests
{
    private static readonly Lazy<ContractDoc> Doc = new(() => new ContractDoc(File.ReadAllLines(TestSupport.RepoFile("docs/api-contracts/v1.md"))));

    private static string[] Names(Type type) =>
        type.GetProperties().Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..]).Order(StringComparer.Ordinal).ToArray();

    private static string[] Sorted(IEnumerable<string> values) => values.Order(StringComparer.Ordinal).ToArray();

    // ---- Enum'lar (§3.2) ----

    [Fact]
    public void Stable_enum_values_match_section_3_2_exactly()
    {
        var documented = Doc.Value.Tables("### 3.2").Single()
            .ToDictionary(r => r.First, r => Sorted(Backticks(r.Remainder)));

        var ours = typeof(ContractEnums).GetFields()
            .Where(f => f.Name != nameof(ContractEnums.LeadSort))        // LeadSort §3.2 tablosunda değil, §10 sorgu tablosundadır
            .ToDictionary(f => f.Name, f => Sorted((IReadOnlyList<string>)f.GetValue(null)!));

        Assert.Equal(Sorted(documented.Keys), Sorted(ours.Keys));
        foreach (var (name, values) in documented) Assert.Equal(values, ours[name]);
    }

    [Fact]
    public void Lead_sort_values_match_the_query_table()
    {
        var sortRow = Doc.Value.Tables("## 10")[0].Single(r => r.First == "sort");

        Assert.Equal(Sorted(ContractEnums.LeadSort), Sorted(Backticks(sortRow.Remainder)));
    }

    // ---- DTO alan kümeleri (tablolar) ----

    [Fact]
    public void Page_envelope_matches_section_3_1() =>
        Assert.Equal(Sorted(Doc.Value.Tables("### 3.1").Single().Select(r => r.First)), Names(typeof(PageDto<>)));

    [Fact]
    public void Product_write_and_response_match_section_4()
    {
        var write = Sorted(Doc.Value.Tables("### 4.1").Single().Select(r => r.First));
        Assert.Equal(write, Names(typeof(ProductWriteDto)));

        var extra = Doc.Value.Tables("### 4.2").Single().Select(r => r.First);
        Assert.Equal(Sorted(write.Concat(extra)), Names(typeof(ProductDto)));
    }

    [Fact]
    public void Campaign_create_and_summary_match_section_5()
    {
        // Güncellemede `status` kabul edilir, oluşturmada edilmez ("not accepted").
        var create = Doc.Value.Tables("### 5.1").Single().Select(r => r.First).Where(f => f != "status");
        Assert.Equal(Sorted(create), Names(typeof(CampaignCreateDto)));

        Assert.Equal(Sorted(Doc.Value.Tables("### 5.2").Single().Select(r => r.First)), Names(typeof(CampaignSummaryDto)));
    }

    [Fact]
    public void Icp_profile_has_the_eleven_arrays_of_section_6_1()
    {
        var documented = Sorted(Doc.Value.Tables("### 6.1").Single().Select(r => r.First));

        Assert.Equal(11, documented.Length);
        Assert.Equal(documented, Names(typeof(IcpProfileDto)));
    }

    [Fact]
    public void Icp_requests_match_sections_6_2_and_6_4_and_carry_no_user_edits()
    {
        Assert.Equal(Sorted(Doc.Value.Tables("### 6.2")[0].Select(r => r.First)), Names(typeof(IcpProposeRequestDto)));
        Assert.Equal(Sorted(Doc.Value.Tables("### 6.4")[0].Select(r => r.First)), Names(typeof(ApproveIcpRequestDto)));
        Assert.DoesNotContain("userEdits", Names(typeof(ApproveIcpRequestDto)));
    }

    [Fact]
    public void Candidate_evidence_metric_and_score_match_section_8()
    {
        Assert.Equal(Sorted(Doc.Value.Tables("### 8.1").Single().Select(r => r.First)), Names(typeof(CandidateDto)));
        Assert.Equal(Sorted(Doc.Value.Tables("### 8.2").Single().Select(r => r.First)), Names(typeof(EvidenceDto)));
        Assert.Equal(Sorted(Doc.Value.Tables("### 8.3")[0].Select(r => r.First)), Names(typeof(AnalysisMetricDto)));

        var tables84 = Doc.Value.Tables("### 8.4");
        Assert.Equal(Sorted(tables84[0].Select(r => r.First)), Names(typeof(ScoreBreakdownItemDto)));
        Assert.Equal(Sorted(tables84[1].Select(r => r.First)), Names(typeof(LeadScoreDto)));
    }

    [Fact]
    public void Lead_query_fields_of_section_10_are_all_supported_by_the_query_record()
    {
        var documented = Doc.Value.Tables("## 10")[0].Select(r => r.First);
        var ours = Names(typeof(LeadQuery));

        Assert.All(documented, field => Assert.Contains(field, ours));
        Assert.Equal(new[] { "demoState" }, ours.Except(documented));      // yalnızca DEMO kaynağının görmezden gelmediği tek ek alan
    }

    // ---- JSON örnekleri ----

    [Fact]
    public void Proposal_and_approval_examples_match_section_6()
    {
        var blocks = Doc.Value.JsonBlocks("## 6");
        var proposal = blocks.Single(b => b.Contains("\"reasoningSummary\"", StringComparison.Ordinal));
        var approved = blocks.Single(b => b.Contains("\"profileVersion\"", StringComparison.Ordinal));

        Assert.Equal(Names(typeof(IcpProposalDto)), Keys(proposal));
        Assert.Equal(Names(typeof(IcpProfileDto)), Keys(proposal, "profile"));
        Assert.Equal(Names(typeof(ApprovedIcpDto)), Keys(approved));
        Assert.Equal(Names(typeof(IcpProfileDto)), Keys(approved, "profile"));
    }

    [Fact]
    public void Product_and_campaign_examples_match_sections_4_and_5()
    {
        var product = Doc.Value.JsonBlocks("### 4.2").Single(b => b.Contains("\"createdAt\"", StringComparison.Ordinal));
        var campaign = Doc.Value.JsonBlocks("## 5").Single(b => b.Contains("\"containsMockData\"", StringComparison.Ordinal));

        Assert.Equal(Names(typeof(ProductDto)), Keys(product));
        Assert.Equal(Names(typeof(CampaignSummaryDto)), Keys(campaign));
        Assert.Equal(Names(typeof(ProductSummaryDto)), Keys(campaign, "product"));
    }

    [Fact]
    public void Lead_list_example_matches_section_10()
    {
        var json = Doc.Value.JsonBlocks("## 10").Single();

        Assert.Equal(Names(typeof(LeadPageDto)), Keys(json));
        Assert.Equal(Names(typeof(LeadListItemDto)), Keys(json, "items", 0));
        Assert.Equal(Names(typeof(CandidateDto)), Keys(json, "items", 0, "candidate"));
        Assert.Equal(Names(typeof(LeadScoreSummaryDto)), Keys(json, "items", 0, "score"));
        Assert.Equal(Names(typeof(LeadFacetsDto)), Keys(json, "facets"));
        Assert.Equal(Names(typeof(FacetValueDto)), Keys(json, "facets", "platforms", 0));
    }

    [Fact]
    public void Lead_detail_example_matches_section_11()
    {
        var json = Doc.Value.JsonBlocks("## 11").Single();

        Assert.Equal(Names(typeof(LeadDetailDto)), Keys(json));
        Assert.Equal(Names(typeof(CandidateDto)), Keys(json, "candidate"));
        Assert.Equal(Names(typeof(PrefilterDto)), Keys(json, "prefilter"));
        Assert.Equal(Names(typeof(LeadAnalysisDto)), Keys(json, "analysis"));
        Assert.Equal(Names(typeof(AnalysisMetricDto)), Keys(json, "analysis", "metrics", 0));
        Assert.Equal(Names(typeof(NeedSignalDto)), Keys(json, "analysis", "needSignals", 0));
        Assert.Equal(Names(typeof(EvidenceDto)), Keys(json, "analysis", "evidence", 0));
        Assert.Equal(Names(typeof(LeadScoreDto)), Keys(json, "score"));
        Assert.Equal(Names(typeof(ScoreBreakdownItemDto)), Keys(json, "score", "breakdown", 0));
    }

    [Fact]
    public void Research_job_dtos_and_examples_match_section_7()
    {
        var tables = Doc.Value.Tables("### 7.2");
        Assert.Equal(Sorted(tables[0].Select(r => r.First)), Names(typeof(ResearchJobDto)));
        Assert.Equal(Sorted(tables[1].Select(r => r.First)), Names(typeof(ResearchJobErrorDto)));

        var blocks = Doc.Value.JsonBlocks("## 7");
        Assert.Equal(Names(typeof(ResearchStartRequestDto)), Keys(blocks[0]));
        foreach (var example in blocks.Skip(1))
            Assert.Equal(Names(typeof(ResearchJobDto)), Keys(example));
        Assert.Equal(Names(typeof(ResearchJobErrorDto)), Keys(blocks[^1], "error"));
    }

    [Fact]
    public void Current_icp_is_the_flat_object_of_section_6_3()
    {
        var text = string.Join('\n', Doc.Value.Lines("### 6.3"));
        var braces = System.Text.RegularExpressions.Regex.Match(text, @"`\{ (campaignId[^}]*) \}`");
        Assert.True(braces.Success, "v1.md §6.3 düz yanıt alan listesi bulunamadı.");

        var documented = braces.Groups[1].Value.Split(',').Select(f => f.Trim()).Order(StringComparer.Ordinal);
        Assert.Equal(documented, Names(typeof(CurrentIcpDto)).Where(n => n != "isApproved").Order(StringComparer.Ordinal));
        Assert.Contains("one flat object", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Problem_types_match_the_urns_in_section_12()
    {
        var types = Doc.Value.JsonBlocks("## 12")
            .Select(b => JsonDocument.Parse(b).RootElement.GetProperty("type").GetString()!)
            .Where(t => !t.Contains("csrf", StringComparison.Ordinal))      // CSRF 400'ü API'ye özgüdür; arayüz akışında yoktur
            .ToArray();

        var ours = Enum.GetValues<ProblemKind>().Select(ProblemTypes.For);
        Assert.Equal(Sorted(types), Sorted(ours));
    }

    // ---- Yardımcılar ----

    private static string[] Keys(string json, params object[] path)
    {
        using var document = JsonDocument.Parse(json);
        var element = document.RootElement;
        foreach (var step in path)
            element = step is int index ? element.EnumerateArray().ElementAt(index) : element.GetProperty((string)step);
        return Sorted(element.EnumerateObject().Select(p => p.Name));
    }

    private static IEnumerable<string> Backticks(string text) => BacktickRegex().Matches(text).Select(m => m.Groups[1].Value);

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex BacktickRegex();

    /// <summary>v1.md'nin başlık, tablo ve json kod bloklarına yapılandırılmış erişim.</summary>
    private sealed class ContractDoc
    {
        private readonly string[] _lines;

        public ContractDoc(string[] lines) => _lines = lines;

        private IEnumerable<string> SectionLines(string headingPrefix)
        {
            var start = Array.FindIndex(_lines, l => l.StartsWith(headingPrefix, StringComparison.Ordinal));
            if (start < 0) throw new InvalidOperationException($"v1.md başlığı bulunamadı: {headingPrefix}");

            var level = _lines[start].TakeWhile(c => c == '#').Count();
            for (var i = start + 1; i < _lines.Length; i++)
            {
                var hashes = _lines[i].TakeWhile(c => c == '#').Count();
                if (hashes is > 0 and var h && h <= level && _lines[i].Length > h && _lines[i][h] == ' ') yield break;
                yield return _lines[i];
            }
        }

        /// <summary>Bölümdeki her tablo: satırlar (ilk hücredeki `kod` belirteci, kalan hücre metni).</summary>
        public List<List<(string First, string Remainder)>> Tables(string headingPrefix)
        {
            var tables = new List<List<(string First, string Remainder)>>();
            List<(string First, string Remainder)>? current = null;
            foreach (var line in SectionLines(headingPrefix))
            {
                if (!line.StartsWith('|'))
                {
                    current = null;
                    continue;
                }

                if (current is null)
                {
                    current = [];
                    tables.Add(current);
                    continue;              // başlık satırı
                }

                if (line.StartsWith("|---", StringComparison.Ordinal) || line.StartsWith("|:--", StringComparison.Ordinal)) continue;

                var cells = line.Trim('|').Split('|');
                var first = Backticks(cells[0]).FirstOrDefault();
                if (first is not null) current.Add((first, string.Join('|', cells.Skip(1))));
            }

            return tables;
        }

        public IEnumerable<string> Lines(string headingPrefix) => SectionLines(headingPrefix);

        public List<string> JsonBlocks(string headingPrefix)
        {
            var blocks = new List<string>();
            var buffer = new List<string>();
            var inside = false;
            foreach (var line in SectionLines(headingPrefix))
            {
                if (line.StartsWith("```json", StringComparison.Ordinal)) { inside = true; buffer.Clear(); continue; }
                if (inside && line.StartsWith("```", StringComparison.Ordinal)) { inside = false; blocks.Add(string.Join('\n', buffer)); continue; }
                if (inside) buffer.Add(line);
            }

            return blocks;
        }
    }
}
