using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Leads;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Web.Controllers;

/// <summary>
/// Campaign lead pages (INTEG-02). Thin by design: routing and result selection only; the use cases live in
/// <see cref="LeadWorkspacePresenter"/>. Campaign ownership and lead membership are revalidated by the Application
/// services on every call, so a foreign campaign or lead is the same 404 page as a missing one.
/// </summary>
[ContractProblems]
[Route("campaigns/{campaignId}/leads")]
public sealed class LeadsController(LeadWorkspacePresenter presenter) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(
        string campaignId,
        [FromQuery] LeadQueryViewModel query,
        CancellationToken cancellationToken)
    {
        var model = await presenter.LeadWorkspaceAsync(campaignId, query, cancellationToken);
        if (model is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("NotFoundPage");
        }

        if (model.State == LeadListState.Error)
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;

        return View(model);
    }

    /// <summary>
    /// The detail fragment the page refreshes with JavaScript. 401/403 come back as status codes, not as redirects
    /// (a fetch must not paint a login page into the panel); the body is a fixed Turkish text.
    /// </summary>
    [HttpGet("{leadId}/detail")]
    public async Task<IActionResult> Detail(string campaignId, string leadId, CancellationToken cancellationToken)
    {
        try
        {
            var detail = await presenter.LeadDetailAsync(campaignId, leadId, cancellationToken);
            return detail is null ? NotFound() : PartialView("_LeadDetail", detail);
        }
        catch (ContractProblemException problem)
        {
            return SafeError(LeadProblemMessages.For(problem.Kind), LeadProblemMessages.StatusFor(problem.Kind));
        }
        catch (Exception exception) when (exception is DataSourceUnavailableException or InvalidDataException)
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
