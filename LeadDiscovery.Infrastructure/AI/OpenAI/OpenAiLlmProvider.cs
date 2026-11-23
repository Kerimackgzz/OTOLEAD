using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeadDiscovery.Application.Abstractions.AI;

namespace LeadDiscovery.Infrastructure.AI.OpenAI;

/// <summary>
/// <see cref="ILlmProvider"/>'ın OpenAI Chat Completions uygulaması. JSON modunda (<c>response_format: json_object</c>)
/// çalışır; şema API'ye değil prompt'a eklenir ve yanıt <c>StructuredLlmClient</c> tarafından şemaya karşı doğrulanır
/// (geçersizse tek onarım denemesi). Sınır dışına yalnızca <see cref="LlmProviderException"/> çıkar: ham HTTP gövdesi,
/// API anahtarı veya prompt içeriği ne iletiye ne loga yazılır.
/// </summary>
public sealed class OpenAiLlmProvider : ILlmProvider
{
    public const string ProviderId = "openai";

    private readonly HttpClient _http;
    private readonly OpenAiOptions _options;
    private readonly TimeProvider _time;
    private readonly Uri _endpoint;
    private readonly Lock _spendGate = new();
    private DateOnly _spendDay;
    private decimal _spentTodayUsd;

    public OpenAiLlmProvider(HttpClient http, OpenAiOptions options, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.ApiKey))
            throw new ArgumentException("OpenAI API key is required (OpenAI:ApiKey).", nameof(options));
        if (string.IsNullOrWhiteSpace(options.Model))
            throw new ArgumentException("OpenAI model is required (OpenAI:Model).", nameof(options));

        var baseUrl = options.BaseUrl.EndsWith('/') ? options.BaseUrl : options.BaseUrl + "/";
        _endpoint = new Uri(new Uri(baseUrl, UriKind.Absolute), "chat/completions");
        _http = http;
        _options = options;
        _time = time ?? TimeProvider.System;
    }

    public string ProviderName => ProviderId;

    public bool IsMock => false;

    public async Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        EnsureSpendAvailable();

        var model = string.IsNullOrWhiteSpace(request.ModelHint) ? _options.Model : request.ModelHint;
        using var message = new HttpRequestMessage(HttpMethod.Post, _endpoint)
        {
            Content = new StringContent(BuildBody(request, model), Encoding.UTF8, "application/json")
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient.Timeout: the caller did not cancel.
            throw new LlmProviderException(LlmFailureKind.Timeout);
        }
        catch (HttpRequestException)
        {
            throw new LlmProviderException(LlmFailureKind.Transient);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw MapFailure(response);

            string json;
            try
            {
                json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new LlmProviderException(LlmFailureKind.Timeout);
            }
            catch (HttpRequestException)
            {
                throw new LlmProviderException(LlmFailureKind.Transient);
            }

            return ParseSuccess(json, request, model);
        }
    }

    private string BuildBody(LlmRequest request, string model)
    {
        var system = request.SystemPrompt;
        if (!string.IsNullOrWhiteSpace(request.JsonSchema))
        {
            system += "\n\nReturn one JSON object that conforms to this JSON Schema. Output JSON only.\n" + request.JsonSchema;
        }

        var body = new JsonObject
        {
            ["model"] = model,
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = system },
                new JsonObject { ["role"] = "user", ["content"] = request.UserPrompt }),
            ["response_format"] = new JsonObject { ["type"] = "json_object" },
            ["max_completion_tokens"] = request.MaxOutputTokens
        };
        if (!_options.OmitTemperature)
            body["temperature"] = request.Temperature;

        return body.ToJsonString();
    }

    private LlmResponse ParseSuccess(string json, LlmRequest request, string requestedModel)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var choice = root.GetProperty("choices")[0];
            var content = choice.GetProperty("message").GetProperty("content").GetString();
            var finishReason = choice.TryGetProperty("finish_reason", out var finish) ? finish.GetString() : null;

            // A truncated or filtered answer is never valid structured output.
            if (string.IsNullOrWhiteSpace(content) || finishReason is "length" or "content_filter")
                throw new LlmProviderException(LlmFailureKind.InvalidResponse);

            var inputTokens = 0;
            var outputTokens = 0;
            if (root.TryGetProperty("usage", out var usage))
            {
                inputTokens = usage.TryGetProperty("prompt_tokens", out var p) && p.TryGetInt32(out var pi) ? pi : 0;
                outputTokens = usage.TryGetProperty("completion_tokens", out var c) && c.TryGetInt32(out var ci) ? ci : 0;
            }

            var cost = (inputTokens * _options.InputPricePerMillionUsd + outputTokens * _options.OutputPricePerMillionUsd) / 1_000_000m;
            RecordSpend(cost);

            var returnedModel = root.TryGetProperty("model", out var modelElement) ? modelElement.GetString() : null;
            return new LlmResponse
            {
                Content = content,
                Provenance = new AiProvenance(
                    ProviderId,
                    string.IsNullOrWhiteSpace(returnedModel) ? requestedModel : returnedModel,
                    $"{request.PromptId}@{request.PromptVersion}",
                    isMock: false,
                    _time.GetUtcNow()),
                InputTokens = inputTokens,
                OutputTokens = outputTokens,
                EstimatedCostUsd = cost,
                FinishReason = finishReason
            };
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            throw new LlmProviderException(LlmFailureKind.InvalidResponse);
        }
    }

    private LlmProviderException MapFailure(HttpResponseMessage response)
    {
        // Only the status code and Retry-After are used; the body (which may echo the prompt) is never read.
        var status = (int)response.StatusCode;
        switch (status)
        {
            case 401 or 403:
                return new LlmProviderException(LlmFailureKind.Authentication);
            case 408:
                return new LlmProviderException(LlmFailureKind.Timeout);
            case 429:
                return new LlmProviderException(LlmFailureKind.RateLimited, RetryAfter(response));
            case 400 or 404 or 413 or 422:
                return new LlmProviderException(LlmFailureKind.InvalidRequest);
            case >= 500:
                return new LlmProviderException(LlmFailureKind.Transient, RetryAfter(response));
            default:
                return new LlmProviderException(LlmFailureKind.ProviderError);
        }
    }

    private TimeSpan? RetryAfter(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        if (header?.Delta is { } delta)
            return delta;
        if (header?.Date is { } date)
            return date - _time.GetUtcNow();
        return null;
    }

    private void EnsureSpendAvailable()
    {
        if (_options.DailyBudgetUsd <= 0)
            return;

        lock (_spendGate)
        {
            RollDay();
            if (_spentTodayUsd >= _options.DailyBudgetUsd)
                throw new LlmProviderException(LlmFailureKind.BudgetExceeded);
        }
    }

    private void RecordSpend(decimal costUsd)
    {
        if (costUsd <= 0)
            return;

        lock (_spendGate)
        {
            RollDay();
            _spentTodayUsd += costUsd;
        }
    }

    private void RollDay()
    {
        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        if (today == _spendDay)
            return;

        _spendDay = today;
        _spentTodayUsd = 0;
    }

    /// <summary>Test gözlemi: bugünün (UTC) tahmini harcaması.</summary>
    public decimal SpentTodayUsd
    {
        get
        {
            lock (_spendGate)
            {
                RollDay();
                return _spentTodayUsd;
            }
        }
    }
}
