using Microsoft.AspNetCore.Http;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Campaigns;
using LeadDiscovery.Web.ViewModels.Icp;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Tests.Frontend.Hosting;

// Referans controller (docs/agents/frontend-reference): Agent 2'nin gerçek controller'ları aynı rota ve model sözleşmesini sağlar.
[Route("campaigns")]
public sealed class CampaignsController : Controller
{
    private readonly WorkspacePresenter _presenter;

    public CampaignsController(WorkspacePresenter presenter) => _presenter = presenter;

    [HttpGet("")]
    [HttpGet("~/")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try
        {
            return View(await _presenter.CampaignListAsync(ct));
        }
        catch (DataSourceUnavailableException)
        {
            return View(new CampaignListViewModel { ErrorMessage = "Kampanyalar şu anda yüklenemedi. Veri kaynağına ulaşılamıyor." });
        }
    }

    [HttpGet("new")]
    public IActionResult New() => View("ProductForm", new ProductFormViewModel());

    [HttpPost("new"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormViewModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("ProductForm", form);

        var id = await _presenter.CreateCampaignAsync(form, ct);
        TempData["Success"] = "Kampanya oluşturuldu. Aşağıdaki ICP kriterlerini gözden geçirip onaylayın.";
        return RedirectToAction(nameof(Icp), new { id });
    }

    [HttpGet("{id}/edit")]
    public async Task<IActionResult> Edit(string id, CancellationToken ct)
    {
        var form = await _presenter.ProductFormAsync(id, ct);
        if (form is null) return NotFoundPage();

        ViewData["CampaignName"] = await _presenter.CampaignNameAsync(id, ct);
        return View("ProductForm", form);
    }

    [HttpPost("{id}/edit"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(string id, ProductFormViewModel form, CancellationToken ct)
    {
        form.CampaignId = id;
        if (!ModelState.IsValid)
        {
            ViewData["CampaignName"] = await _presenter.CampaignNameAsync(id, ct);
            return View("ProductForm", form);
        }

        await _presenter.UpdateProductAsync(id, form, ct);
        TempData["Success"] = "Ürün bilgisi güncellendi. Bu demoda mevcut ICP önerisi otomatik yenilenmez.";
        return RedirectToAction(nameof(Icp), new { id });
    }

    [HttpGet("{id}/icp")]
    public async Task<IActionResult> Icp(string id, CancellationToken ct)
    {
        var model = await _presenter.IcpReviewAsync(id, null, ct);
        return model is null ? NotFoundPage() : View(model);
    }

    [HttpPost("{id}/icp"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveIcp(string id, IcpApprovalInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            var model = await _presenter.IcpReviewAsync(id, input, ct);
            return model is null ? NotFoundPage() : View("Icp", model);
        }

        var revision = await _presenter.ApproveIcpAsync(id, input, ct);
        if (revision is null) return NotFoundPage();

        TempData["Success"] = $"ICP onaylandı (revizyon {revision}).";
        return RedirectToAction(nameof(Icp), new { id });
    }

    private ViewResult NotFoundPage()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("NotFoundPage");
    }
}
