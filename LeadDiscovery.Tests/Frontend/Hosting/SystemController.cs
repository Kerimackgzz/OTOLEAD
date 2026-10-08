using Microsoft.AspNetCore.Http;
using System.Diagnostics;
using LeadDiscovery.Web.ViewModels.Common;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Tests.Frontend.Hosting;

// Referans controller (docs/agents/frontend-reference).
public sealed class SystemController : Controller
{
    // Referans controller (docs/agents/frontend-reference): Agent 2'nin gerçek controller'ları aynı rota ve model sözleşmesini sağlar.
    [Route("error")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
            View("Error", new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

    [Route("error/{code:int}")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult StatusCodePage(int code)
    {
        Response.StatusCode = code;
        return code == 404
            ? View("NotFoundPage")
            : View("Error", new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
