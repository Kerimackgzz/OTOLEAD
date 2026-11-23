using System.Text.Json;
using System.Text.Json.Nodes;
using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Infrastructure.AI.Prompts;

namespace LeadDiscovery.Infrastructure.AI.Mock;

/// <summary>
/// <c>lead.analyze.batch</c> için deterministik ÖRNEK çıktı: her aday için tek adaylık mock yanıtlayıcıyı çalıştırır ve
/// <c>candidateIndex</c> ekleyerek tek bir <c>{"analyses":[...]}</c> yanıtında toplar. Gerçek analiz DEĞİLDİR; her özet
/// [ÖRNEK/MOCK] etiketlidir (bkz. <see cref="MockLeadAnalysisResponder"/>).
/// </summary>
internal static class MockLeadAnalysisBatchResponder
{
    public static string Respond(LlmRequest request)
    {
        if (!request.Variables.TryGetValue("inputJson", out var inputJson))
            throw new LlmProviderException(LlmFailureKind.InvalidRequest);

        var input = JsonSerializer.Deserialize<LeadAnalyzeBatchInput>(inputJson, StructuredLlmClient.JsonOptions)
            ?? throw new LlmProviderException(LlmFailureKind.InvalidRequest);

        var analyses = new JsonArray();
        foreach (var item in input.Candidates)
        {
            var single = new LeadAnalyzePromptInput(input.Product, input.ApprovedIcp, item.Candidate);
            var singleRequest = new LlmRequest
            {
                PromptId = LeadAnalyzePromptV1.Id,
                PromptVersion = LeadAnalyzePromptV1.Version,
                SystemPrompt = request.SystemPrompt,
                UserPrompt = request.UserPrompt,
                Variables = new Dictionary<string, string>
                {
                    ["inputJson"] = JsonSerializer.Serialize(single, LeadAnalyzePromptV1.PromptJsonOptions)
                }
            };

            var analysis = JsonNode.Parse(MockLeadAnalysisResponder.Respond(singleRequest))!.AsObject();
            analysis["candidateIndex"] = item.Index;
            analyses.Add(analysis);
        }

        return new JsonObject { ["analyses"] = analyses }.ToJsonString();
    }
}
