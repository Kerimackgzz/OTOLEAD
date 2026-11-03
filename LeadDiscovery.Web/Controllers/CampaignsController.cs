using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Campaigns;
using LeadDiscovery.Web.ViewModels.Icp;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Web.Controllers;

/// <summary>
/// Campaign pages (INTEG-02). The controller has no business logic: routes, model binding and result selection only;
/// every use case runs in <see cref="WorkspacePresenter"/>, which calls the Application services in process.
/// Page-level v1 problems are handled by <see cref="ContractProblemsAttribute"/> (401 challenge, 403 forbid, one
/// shared 404 page for missing and foreign records); 400 and 409 are form-specific results of the presenter.
/// </summary>
[ContractProblems]
[Route("campaigns")]
public sealed class CampaignsController(WorkspacePresenter presenter) : Controller
{
    public const string CreateRouteName = "campaigns-create";
    public const string UpdateRouteName = "campaigns-update";

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        try
        {
            return View(await presenter.CampaignListAsync(cancellationToken));
        }
        catch (DataSourceUnavailableException)
        {
            return View(new CampaignListViewModel
            {
                ErrorMessage = "Kampanyalar şu anda yüklenemedi. Veri kaynağına ulaşılamıyor."
            });
        }
    }

    [HttpGet("new")]
    public IActionResult New() => View("ProductForm", new ProductFormViewModel());

    // Route names: Api.CampaignsController shares this controller name and has Create/Update actions too, so
    // asp-controller/asp-action link generation may pick the JSON API endpoint. The form targets these names.
    [HttpPost("new", Name = CreateRouteName)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormViewModel form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View("ProductForm", form);

        var result = await presenter.CreateCampaignAsync(form, cancellationToken);
        if (!result.Succeeded)
            return InvalidForm(form, result.Errors);

        TempData["Success"] = "Kampanya oluşturuldu. Aşağıdaki ICP kriterlerini gözden geçirip onaylayın.";
        return RedirectToAction(nameof(Icp), new { id = result.CampaignId });
    }

    [HttpGet("{id}/edit")]
    public async Task<IActionResult> Edit(string id, CancellationToken cancellationToken)
    {
        var form = await presenter.ProductFormAsync(id, cancellationToken);
        if (form is null)
            return NotFoundPage();

        ViewData["CampaignName"] = await presenter.CampaignNameAsync(id, cancellationToken);
        return View("ProductForm", form);
    }

    [HttpPost("{id}/edit", Name = UpdateRouteName)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(string id, ProductFormViewModel form, CancellationToken cancellationToken)
    {
        form.CampaignId = id;
        if (!ModelState.IsValid)
        {
            ViewData["CampaignName"] = await presenter.CampaignNameAsync(id, cancellationToken);
            return View("ProductForm", form);
        }

        var result = await presenter.UpdateProductAsync(id, form, cancellationToken);
        if (result is null)
            return NotFoundPage();

        if (!result.Succeeded)
        {
            ViewData["CampaignName"] = await presenter.CampaignNameAsync(id, cancellationToken);
            return InvalidForm(form, result.Errors);
        }

        TempData["Success"] = "Ürün bilgisi güncellendi. Mevcut ICP önerisi otomatik yenilenmez.";
        return RedirectToAction(nameof(Icp), new { id });
    }

    [HttpGet("{id}/icp")]
    public async Task<IActionResult> Icp(string id, CancellationToken cancellationToken)
    {
        var model = await presenter.IcpReviewAsync(id, null, false, cancellationToken);
        return model is null ? NotFoundPage() : View(model);
    }

    [HttpPost("{id}/icp")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveIcp(string id, IcpApprovalInput input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            var invalid = await presenter.IcpReviewAsync(id, input, false, cancellationToken);
            return invalid is null ? NotFoundPage() : View("Icp", invalid);
        }

        var result = await presenter.ApproveIcpAsync(id, input, cancellationToken);
        if (result is null)
            return NotFoundPage();

        switch (result.Outcome)
        {
            case IcpApprovalOutcome.Conflict:
                // 409 icp-version-conflict: the user's edits are kept and the form is refilled with the current version.
                Response.StatusCode = StatusCodes.Status409Conflict;
                return View("Icp", result.Review);

            case IcpApprovalOutcome.Invalid:
                // 400: server errors are bound to form fields; the server's English text is never shown.
                ModelState.Clear();
                foreach (var error in result.Errors!)
                    ModelState.AddModelError(error.Key, error.Message);
                return View("Icp", result.Review);

            default:
                TempData["Success"] = $"ICP onaylandı (revizyon {result.Revision}).";
                return RedirectToAction(nameof(Icp), new { id });
        }
    }

    /// <summary>
    /// Starts a research job for the approved ICP. Post/redirect/get: success and failure both redirect to the lead
    /// page, carrying a fixed Turkish message in TempData (the server's text is never shown). A missing or foreign
    /// campaign is the shared 404 page.
    /// </summary>
    [HttpPost("{id}/research")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartResearch(string id, CancellationToken cancellationToken)
    {
        var result = await presenter.StartResearchAsync(id, cancellationToken);
        if (result is null)
            return NotFoundPage();

        if (result.Succeeded)
        {
            TempData["Success"] = result.Message;
            return RedirectToAction("Index", "Leads", new { campaignId = id, job = result.JobId });
        }

        TempData["Error"] = result.Reference is null ? result.Message : $"{result.Message} Başvuru kodu: {result.Reference}";
        return RedirectToAction("Index", "Leads", new { campaignId = id });
    }

    private ViewResult InvalidForm(ProductFormViewModel form, IReadOnlyList<FormError> errors)
    {
        foreach (var error in errors)
            ModelState.AddModelError(error.Key, error.Message);
        return View("ProductForm", form);
    }

    private ViewResult NotFoundPage()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("NotFoundPage");
    }
}
