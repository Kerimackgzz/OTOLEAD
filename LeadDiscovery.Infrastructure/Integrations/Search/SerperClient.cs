using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Usage;

namespace LeadDiscovery.Infrastructure.Integrations.Search;

/// <summary>Tek bir Google arama sonucu (yalnızca başlık, bağlantı ve özet; sayfanın kendisi hiç çekilmez).</summary>
public sealed record WebSearchHit(string Title, string Link, string? Snippet);

/// <summary>
/// Serper.dev <c>/search</c> uç noktası için ince istemci. Yalnızca arama sonucu başlığı/bağlantısı/özeti okunur; sonuç
/// sayfalarına (LinkedIn dahil) hiçbir istek yapılmaz. Sınır dışına yalnızca <see cref="SourceUnavailableException"/> çıkar:
/// ham gövde, anahtar ve sorgu metni ne iletiye ne loga yazılır.
/// </summary>
public sealed class SerperClient
{
    private readonly HttpClient _http;
    private readonly SerperOptions _options;
    private readonly TimeProvider _time;
    private readonly Uri _endpoint;
    private readonly Lock _gate = new();
    private DateOnly _day;
    private int _queriesToday;

    private readonly IUsageRecorder _usage;

    public SerperClient(HttpClient http, SerperOptions options, TimeProvider? time = null, IUsageRecorder? usage = null)
    {
        _usage = usage ?? new NullUsageRecorder();
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.ApiKey))
            throw new ArgumentException("Serper API key is required (Serper:ApiKey).", nameof(options));

        var baseUrl = options.BaseUrl.EndsWith('/') ? options.BaseUrl : options.BaseUrl + "/";
        _endpoint = new Uri(new Uri(baseUrl, UriKind.Absolute), "search");
        _http = http;
        _options = options;
        _time = time ?? TimeProvider.System;
    }

    public int QueriesToday
    {
        get
        {
            lock (_gate)
            {
                RollDay();
                return _queriesToday;
            }
        }
    }

    public async Task<IReadOnlyList<WebSearchHit>> SearchAsync(
        SourceType sourceType,
        string query,
        int resultCount,
        string? countryCode,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ReserveQuery(sourceType);

        var body = new JsonObject
        {
            ["q"] = query,
            ["num"] = Math.Clamp(resultCount, 1, 10),
            ["hl"] = _options.Language
        };
        if (countryCode is { Length: 2 })
            body["gl"] = countryCode.ToLowerInvariant();

        using var message = new HttpRequestMessage(HttpMethod.Post, _endpoint)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };
        message.Headers.Add("X-API-KEY", _options.ApiKey);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SourceUnavailableException(sourceType, SourceFailureKind.Timeout);
        }
        catch (HttpRequestException)
        {
            throw new SourceUnavailableException(sourceType, SourceFailureKind.Transient);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw MapFailure(sourceType, response);

            try
            {
                var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                var hits = Parse(json);

                // A successful query is billed whether or not it returned results.
                await _usage.RecordAsync(
                    new UsageRecord(UsageKind.Search, $"search.{sourceType}", "serper", null, 0, 0, _options.CostPerQueryUsd, false),
                    cancellationToken).ConfigureAwait(false);
                return hits;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new SourceUnavailableException(sourceType, SourceFailureKind.Timeout);
            }
            catch (Exception exception) when (exception is JsonException or HttpRequestException or InvalidOperationException)
            {
                throw new SourceUnavailableException(sourceType, SourceFailureKind.Transient);
            }
        }
    }

    internal static IReadOnlyList<WebSearchHit> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("organic", out var organic) || organic.ValueKind != JsonValueKind.Array)
            return [];

        var hits = new List<WebSearchHit>();
        foreach (var item in organic.EnumerateArray())
        {
            var title = item.TryGetProperty("title", out var t) ? t.GetString() : null;
            var link = item.TryGetProperty("link", out var l) ? l.GetString() : null;
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(link))
                continue;

            var snippet = item.TryGetProperty("snippet", out var s) ? s.GetString() : null;
            hits.Add(new WebSearchHit(title, link, snippet));
        }

        return hits;
    }

    private static SourceUnavailableException MapFailure(SourceType sourceType, HttpResponseMessage response)
    {
        // Only the status code and Retry-After are used; the body is never read.
        var status = (int)response.StatusCode;
        return status switch
        {
            // Bad/expired key or no credits left: nothing a retry fixes, so the job is Blocked.
            400 or 401 or 402 or 403 => new SourceUnavailableException(sourceType, SourceFailureKind.PermissionDenied),
            408 => new SourceUnavailableException(sourceType, SourceFailureKind.Timeout),
            429 => new SourceUnavailableException(sourceType, SourceFailureKind.RateLimited, response.Headers.RetryAfter?.Delta),
            >= 500 => new SourceUnavailableException(sourceType, SourceFailureKind.Transient, response.Headers.RetryAfter?.Delta),
            _ => new SourceUnavailableException(sourceType, SourceFailureKind.Transient)
        };
    }

    private void ReserveQuery(SourceType sourceType)
    {
        if (_options.DailyQueryLimit <= 0)
            return;

        lock (_gate)
        {
            RollDay();
            if (_queriesToday >= _options.DailyQueryLimit)
                throw new SourceUnavailableException(sourceType, SourceFailureKind.RateLimited);

            _queriesToday++;
        }
    }

    private void RollDay()
    {
        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        if (today == _day)
            return;

        _day = today;
        _queriesToday = 0;
    }
}
