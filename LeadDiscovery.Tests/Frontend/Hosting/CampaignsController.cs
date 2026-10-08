using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Tests.Frontend.Hosting;

// Kabuk testleri için yer tutucu: yalnızca gezinme bağlantılarının hedeflerini sağlar.
// FRONT-02 (feat/frontend-product-icp) bunu tam referans controller ile değiştirir.
[Route("campaigns")]
public sealed class CampaignsController : Controller
{
    [HttpGet("")]
    [HttpGet("~/")]
    public IActionResult Index() => Content("kampanyalar");

    [HttpGet("new")]
    public IActionResult New() => Content("yeni kampanya");
}
