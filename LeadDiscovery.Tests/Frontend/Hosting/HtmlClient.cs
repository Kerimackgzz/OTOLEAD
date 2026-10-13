using System.Net;
using AngleSharp;
using AngleSharp.Dom;

namespace LeadDiscovery.Tests.Frontend.Hosting;

internal static class HtmlClient
{
    public static async Task<IDocument> ParseAsync(HttpResponseMessage response) =>
        await ParseHtmlAsync(await response.Content.ReadAsStringAsync());

    public static async Task<IDocument> ParseHtmlAsync(string html) =>
        await BrowsingContext.New(Configuration.Default).OpenAsync(r => r.Content(html));

    public static async Task<IDocument> GetDocumentAsync(this HttpClient client, string url, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await client.GetAsync(new Uri(url, UriKind.Relative));
        Assert.Equal(expected, response.StatusCode);
        return await ParseAsync(response);
    }

    /// <summary>Formu GET ile açıp anti-forgery belirtecini alır, alanlarla birlikte POST eder.</summary>
    public static async Task<HttpResponseMessage> PostFormAsync(
        this HttpClient client, string formUrl, string postUrl, Dictionary<string, string> fields) =>
        await client.PostFormPairsAsync(formUrl, postUrl, fields);

    /// <summary>Aynı alan adı birden çok kez gönderilebilir (onay kutusu grupları).</summary>
    public static async Task<HttpResponseMessage> PostFormPairsAsync(
        this HttpClient client, string formUrl, string postUrl, IEnumerable<KeyValuePair<string, string>> fields)
    {
        var form = await client.GetDocumentAsync(formUrl);
        var token = form.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        using var content = new FormUrlEncodedContent(fields.Append(new KeyValuePair<string, string>("__RequestVerificationToken", token)));
        return await client.PostAsync(new Uri(postUrl, UriKind.Relative), content);
    }
}
