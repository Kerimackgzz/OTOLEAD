using Microsoft.AspNetCore.Http;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Leads;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Tests.Frontend.Hosting;

// Referans controller (docs/agents/frontend-reference): Agent 2'nin gerçek controller'ları aynı rota ve model sözleşmesini sağlar.
// [ContractProblems]: 401 → giriş, 403 → erişim yok, 404 → bulunamadı sayfası (sayfa istekleri için).
[Route("campaigns/{campaignId}/leads")]
[ContractProblems]
public sealed class LeadsController : Controller
{
    private readonly LeadWorkspacePresenter _presenter;

    public LeadsController(LeadWorkspacePresenter presenter) => _presenter = presenter;

    [HttpGet("")]
    public async Task<IActionResult> Index(string campaignId, [FromQuery] LeadQueryViewModel query, CancellationToken ct)
    {
        var model = await _presenter.LeadWorkspaceAsync(campaignId, query, ct);
        if (model is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("NotFoundPage");
        }

        if (model.State == LeadListState.Error) Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return View(model);
    }

    /// <summary>
    /// Sağ panelin JavaScript ile yenilenmesi için yalnızca detay parçasını döner. Parça isteğinde 401/403 yönlendirme
    /// DEĞİL durum kodu olarak döner (fetch bir giriş sayfasını panele basmasın); gövde sabit Türkçe metindir.
    /// </summary>
    [HttpGet("{leadId}/detail")]
    public async Task<IActionResult> Detail(string campaignId, string leadId, CancellationToken ct)
    {
        try
        {
            var detail = await _presenter.LeadDetailAsync(campaignId, leadId, ct);
            if (detail is null) return NotFound();
            return PartialView("_LeadDetail", detail);
        }
        catch (ContractProblemException problem)
        {
            return SafeError(LeadProblemMessages.For(problem.Kind), LeadProblemMessages.StatusFor(problem.Kind));
        }
        catch (Exception ex) when (ex is DataSourceUnavailableException or InvalidDataException)
        {
            return SafeError(LeadProblemMessages.Unavailable, StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static ContentResult SafeError(string message, int statusCode) => new()
    {
        Content = $"<div class=\"notice notice-danger\" role=\"alert\"><strong>Ayrıntılar yüklenemedi</strong><p>{System.Net.WebUtility.HtmlEncode(message)}</p></div>",
        ContentType = "text/html; charset=utf-8",
        StatusCode = statusCode
    };
}
