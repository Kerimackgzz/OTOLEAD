using LeadDiscovery.Web.ViewModels.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Tests.Frontend.Hosting;

// REFERANS controller (docs/agents/frontend-reference/AccountController.cs.txt): Agent 2'nin gerçek AccountController'ı
// aynı rota, görünüm adı ve model bağlama sözleşmesini sağlar. Burada Identity/SignInManager YOKTUR; kimlik doğrulama
// yalnızca model durumunu üretmek için simüle edilir. Bu sınıf GERÇEK giriş/kayıt akışını sınamaz ve öyle sunulmaz.
[AllowAnonymous]
[Route("account")]
public sealed class AccountController : Controller
{
    [HttpGet("login")]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost("login")]
    [ValidateAntiForgeryToken]
    public IActionResult Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        // Gerçek controller: SignInManager.PasswordSignInAsync(..., lockoutOnFailure: true). E-posta/parola loglanmaz.
        if (model.Email.StartsWith("kilitli@", StringComparison.Ordinal))
            ModelState.AddModelError(string.Empty, AccountMessages.LockedOut);
        else
            ModelState.AddModelError(string.Empty, AccountMessages.InvalidCredentials);

        return View(model);
    }

    [HttpGet("register")]
    public IActionResult Register(string? returnUrl = null) => View(new RegisterViewModel { ReturnUrl = returnUrl });

    [HttpPost("register")]
    [ValidateAntiForgeryToken]
    public IActionResult Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        // Gerçek controller: UserManager.CreateAsync; her IdentityError için AccountMessages.FromIdentityCode(error.Code).
        ModelState.AddModelError(string.Empty, AccountMessages.FromIdentityCode("DuplicateEmail"));
        ModelState.AddModelError(string.Empty, AccountMessages.FromIdentityCode("PasswordRequiresUpper"));
        return View(model);
    }

    [HttpPost("logout")]
    [ValidateAntiForgeryToken]
    public IActionResult Logout() => RedirectToAction(nameof(Login));

    [HttpGet("access-denied")]
    public IActionResult AccessDenied() => View();
}
