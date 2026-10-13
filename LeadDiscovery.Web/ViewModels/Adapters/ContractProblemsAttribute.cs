using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace LeadDiscovery.Web.ViewModels.Adapters;

/// <summary>
/// MVC sayfaları için v1 hata sözleşmesinin sayfa davranışı. Controller'a (veya tüm controller'lara) eklenir:
/// <list type="bullet">
/// <item><b>401</b> → <c>Challenge()</c>: Identity çerez işleyicisi <c>/account/login?ReturnUrl=…</c>'e yönlendirir.</item>
/// <item><b>403</b> → <c>Forbid()</c>: <c>/account/access-denied</c>'e yönlendirir.</item>
/// <item><b>404</b> → yardımcı “bulunamadı” sayfası, <c>404</c> durumuyla. Eksik kayıt ile başka kiracının kaydı AYNI sayfayı alır:
/// varlığı sızdırılmaz (v1 §12.3).</item>
/// </list>
/// 400 doğrulama ve 409 ICP sürüm çakışması forma özgüdür; presenter bunları sonuç olarak döner, burada ele alınmaz.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ContractProblemsAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not ContractProblemException problem) return;

        switch (problem.Kind)
        {
            case ProblemKind.Unauthorized:
                context.Result = new ChallengeResult();
                context.ExceptionHandled = true;
                break;

            case ProblemKind.Forbidden:
                context.Result = new ForbidResult();
                context.ExceptionHandled = true;
                break;

            case ProblemKind.NotFound:
                context.Result = new ViewResult
                {
                    ViewName = "NotFoundPage",
                    StatusCode = StatusCodes.Status404NotFound,
                    ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), context.ModelState),
                    TempData = context.HttpContext.RequestServices.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(context.HttpContext)
                };
                context.ExceptionHandled = true;
                break;
        }
    }
}
