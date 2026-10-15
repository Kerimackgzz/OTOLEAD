using LeadDiscovery.Application.Account;
using LeadDiscovery.Web.ViewModels.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Web.Controllers;

/// <summary>
/// Cookie sign-in pages (AUTH-01). The views and message texts belong to the Frontend; this controller only
/// delegates to <see cref="IAccountService"/>, validates the return URL and maps outcomes to model state.
/// </summary>
[Route("account")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountController(IAccountService accounts) : Controller
{
    private const string DefaultRedirect = "/campaigns";

    [AllowAnonymous]
    [HttpGet("login")]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [AllowAnonymous]
    [HttpPost("login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var outcome = await accounts.LoginAsync(model.Email, model.Password, model.RememberMe);
        if (outcome == LoginOutcome.Succeeded)
            return RedirectAfterSignIn(model.ReturnUrl);

        ModelState.AddModelError(
            string.Empty,
            outcome == LoginOutcome.LockedOut ? AccountMessages.LockedOut : AccountMessages.InvalidCredentials);
        return View(model);
    }

    [AllowAnonymous]
    [HttpGet("register")]
    public IActionResult Register(string? returnUrl = null) => View(new RegisterViewModel { ReturnUrl = returnUrl });

    [AllowAnonymous]
    [HttpPost("register")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var outcome = await accounts.RegisterAsync(model.Email, model.Password);
        if (outcome.Succeeded)
            return RedirectAfterSignIn(model.ReturnUrl);

        foreach (var message in outcome.ErrorCodes.Select(AccountMessages.FromIdentityCode).Distinct())
            ModelState.AddModelError(string.Empty, message);
        return View(model);
    }

    [HttpPost("logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await accounts.LogoutAsync();
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet("access-denied")]
    public IActionResult AccessDenied() => View();

    // Open redirects are forbidden: only application-local paths are honoured.
    private LocalRedirectResult RedirectAfterSignIn(string? returnUrl) =>
        LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : DefaultRedirect);
}
