using LeadDiscovery.Application.Abstractions.AI.Icp;
using System.Text.Json.Nodes;
using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Icp;
using LeadDiscovery.Infrastructure.AI.Mock;
using LeadDiscovery.Infrastructure.AI.Prompts;
using Microsoft.Extensions.Logging;

namespace LeadDiscovery.Tests.AI;

internal static class TestSupport
{
    /// <summary>Altyapı testleri için küçük, ürün bağımsız şema; gerçek prompt şemalarından ayrı tutulur.</summary>
    public const string EchoSchema = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "$id": "https://leaddiscovery.local/schemas/test-echo.json",
          "type": "object",
          "additionalProperties": false,
          "required": ["name", "count"],
          "properties": {
            "name": { "type": "string", "minLength": 1 },
            "count": { "type": "integer", "minimum": 0, "maximum": 10 }
          }
        }
        """;

    public const string ValidEchoJson = """{ "name": "alpha", "count": 3 }""";

    public static readonly DateTimeOffset Now = new(2026, 10, 8, 9, 30, 0, TimeSpan.Zero);

    /// <summary>Altyapı derlemesine gömülü şema/fixture dosyasını okur.</summary>
    public static string ReadEmbedded(string fileName)
    {
        var assembly = typeof(MockLlmProvider).Assembly;
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("." + fileName, StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Fixture JSON'unu düzenleyip döndürür; geçersiz varyantlar üretmek için.</summary>
    public static string Mutate(string json, Action<JsonObject> change)
    {
        var node = JsonNode.Parse(json)!.AsObject();
        change(node);
        return node.ToJsonString();
    }

    public static ProductBrief FintechB2C(string? country = "GB") => new()
    {
        Name = "Örnek Dijital Kart Uygulaması",
        SalesModel = SalesModel.B2C,
        Description = "Bireysel kullanıcılar için sanal kart ve harcama takibi.",
        SolvedProblem = "Yurt dışı kart ücretleri ve dağınık harcama takibi.",
        Country = country,
        MinPrice = 0,
        MaxPrice = 10,
        Currency = "GBP"
    };

    public static ProductBrief SaasB2B(string? country = "GB") => new()
    {
        Name = "Örnek Gider Yönetimi",
        SalesModel = SalesModel.B2B,
        Description = "KOBİ'ler için gider ve harcama yönetimi.",
        SolvedProblem = "Ay sonu kapanışının gecikmesi.",
        Country = country,
        MinPrice = 200,
        MaxPrice = 2000,
        Currency = "GBP",
        TargetIndustries = ["Software"]
    };

    public static PromptTemplate EchoPrompt() =>
        new("test.echo", "1.0.0", "system rules", "Echo this name: {{name}}", EchoSchema);

    public static IReadOnlyDictionary<string, string> EchoVariables(string name = "alpha") =>
        new Dictionary<string, string> { ["name"] = name };

    public static LlmRequest Request(string promptId = "test.prompt", LlmCostBudget? budget = null) => new()
    {
        PromptId = promptId,
        PromptVersion = "1.0.0",
        SystemPrompt = "system",
        UserPrompt = "user",
        Budget = budget
    };
}

public sealed record EchoOutput(string Name, int Count);

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

/// <summary>Biçimlendirilmiş log iletilerini toplar; log içeriği testlerinde kullanılır.</summary>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    private readonly List<string> _messages = [];

    public IReadOnlyList<string> Messages => _messages;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        _messages.Add(formatter(state, exception));
        if (exception is not null)
            _messages.Add(exception.ToString());
    }
}
