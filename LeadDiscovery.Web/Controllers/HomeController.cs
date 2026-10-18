using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Web.Controllers;

/// <summary>
/// The site root. The fallback authorization policy already sends an anonymous visitor to the login page (with the
/// return URL); a signed-in user goes on to their campaigns.
/// </summary>
public sealed class HomeController : Controller
{
    [HttpGet("~/")]
    public IActionResult Index() => RedirectToAction("Index", "Campaigns");
}
