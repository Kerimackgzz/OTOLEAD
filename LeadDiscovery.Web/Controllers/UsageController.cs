using LeadDiscovery.Web.ViewModels.Usage;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Web.Controllers;

/// <summary>
/// Maliyet sayfası: araştırma işi başına, kampanya başına ve genel toplam token ile USD/TL harcaması. Yalnızca
/// oturumdaki kullanıcının kayıtları okunur. Maliyetler çağrı anındaki fiyat ayarlarıyla yapılan TAHMİNdir; kesin tutar
/// için OpenAI ve Serper panellerine bakın.
/// </summary>
[Route("usage")]
public sealed class UsageController(UsagePresenter presenter) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await presenter.BuildAsync(cancellationToken));
}
