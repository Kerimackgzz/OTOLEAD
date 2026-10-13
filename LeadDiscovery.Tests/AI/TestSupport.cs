using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Infrastructure.AI;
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
