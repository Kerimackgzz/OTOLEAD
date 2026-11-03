using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Campaigns;
using LeadDiscovery.Web.ViewModels.Icp;
using LeadDiscovery.Web.ViewModels.Leads;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Tests.Frontend.Hosting;

// Referans controller (docs/agents/frontend-reference): Agent 2'nin gerçek controller'ları aynı rota ve model sözleşmesini sağlar.
// [ContractProblems]: v1 hata sözleşmesinin sayfa davranışı — 401 → giriş, 403 → erişim yok, 404 → bulunamadı sayfası.
// 400 (doğrulama) ve 409 (ICP sürüm çakışması) forma özgüdür; presenter bunları sonuç olarak döner ve düzenlemeler korunur.
[ContractProblems]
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

    [HttpPost("new", Name = "campaigns-create"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormViewModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("ProductForm", form);

        var result = await _presenter.CreateCampaignAsync(form, ct);
        if (!result.Succeeded) return InvalidForm(form, result.Errors);

        TempData["Success"] = "Kampanya oluşturuldu. Aşağıdaki ICP kriterlerini gözden geçirip onaylayın.";
        return RedirectToAction(nameof(Icp), new { id = result.CampaignId });
    }

    [HttpGet("{id}/edit")]
    public async Task<IActionResult> Edit(string id, CancellationToken ct)
    {
        var form = await _presenter.ProductFormAsync(id, ct);
        if (form is null) return NotFoundPage();

        ViewData["CampaignName"] = await _presenter.CampaignNameAsync(id, ct);
        return View("ProductForm", form);
    }

    [HttpPost("{id}/edit", Name = "campaigns-update"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(string id, ProductFormViewModel form, CancellationToken ct)
    {
        form.CampaignId = id;
        if (!ModelState.IsValid)
        {
            ViewData["CampaignName"] = await _presenter.CampaignNameAsync(id, ct);
            return View("ProductForm", form);
        }

        var result = await _presenter.UpdateProductAsync(id, form, ct);
        if (result is null) return NotFoundPage();
        if (!result.Succeeded)
        {
            ViewData["CampaignName"] = await _presenter.CampaignNameAsync(id, ct);
            return InvalidForm(form, result.Errors);
        }

        TempData["Success"] = "Ürün bilgisi güncellendi. Bu demoda mevcut ICP önerisi otomatik yenilenmez.";
        return RedirectToAction(nameof(Icp), new { id });
    }

    [HttpGet("{id}/icp")]
    public async Task<IActionResult> Icp(string id, CancellationToken ct)
    {
        var model = await _presenter.IcpReviewAsync(id, null, false, ct);
        return model is null ? NotFoundPage() : View(model);
    }

    [HttpPost("{id}/icp"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveIcp(string id, IcpApprovalInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            var invalid = await _presenter.IcpReviewAsync(id, input, false, ct);
            return invalid is null ? NotFoundPage() : View("Icp", invalid);
        }

        var result = await _presenter.ApproveIcpAsync(id, input, ct);
        if (result is null) return NotFoundPage();

        switch (result.Outcome)
        {
            case IcpApprovalOutcome.Conflict:
                // 409 icp-version-conflict: kullanıcının düzenlemeleri korunur, form güncel sürümle yeniden doldurulur.
                Response.StatusCode = StatusCodes.Status409Conflict;
                return View("Icp", result.Review);

            case IcpApprovalOutcome.Invalid:
                // 400: sunucu hataları form alanlarına bağlanır; sunucunun İngilizce metni gösterilmez.
                ModelState.Clear();
                foreach (var error in result.Errors!) ModelState.AddModelError(error.Key, error.Message);
                return View("Icp", result.Review);

            default:
                TempData["Success"] = $"ICP onaylandı (revizyon {result.Revision}).";
                return RedirectToAction(nameof(Icp), new { id });
        }
    }

    /// <summary>
    /// Araştırmayı başlatır (v1 §7.1). Başarıda iş kimliğiyle lead sayfasına yönlendirir (durum orada gösterilir); hata durumunda
    /// güvenli Türkçe metin <c>TempData["Error"]</c> ile aynı sayfaya taşınır (sunucu metni asla gösterilmez).
    /// </summary>
    [HttpPost("{id}/research"), ValidateAntiForgeryToken]
    public async Task<IActionResult> StartResearch(string id, CancellationToken ct)
    {
        var result = await _presenter.StartResearchAsync(id, ct);
        if (result is null) return NotFoundPage();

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
        foreach (var error in errors) ModelState.AddModelError(error.Key, error.Message);
        return View("ProductForm", form);
    }

    private ViewResult NotFoundPage()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("NotFoundPage");
    }
}
