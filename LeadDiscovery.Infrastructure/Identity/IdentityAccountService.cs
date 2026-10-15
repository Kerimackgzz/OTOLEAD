using LeadDiscovery.Application.Account;
using LeadDiscovery.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace LeadDiscovery.Infrastructure.Identity;

/// <summary>
/// ASP.NET Core Identity cookie sign-in. Nothing here logs or returns the e-mail, the password or the raw
/// identity error descriptions; failures surface only as <see cref="LoginOutcome"/> or stable error codes.
/// </summary>
public sealed class IdentityAccountService(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager) : IAccountService
{
    public async Task<LoginOutcome> LoginAsync(string email, string password, bool rememberMe)
    {
        // The account is registered with UserName = Email, so the e-mail is the sign-in name.
        var result = await signInManager.PasswordSignInAsync(email, password, rememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
            return LoginOutcome.Succeeded;

        return result.IsLockedOut ? LoginOutcome.LockedOut : LoginOutcome.InvalidCredentials;
    }

    public async Task<RegistrationOutcome> RegisterAsync(string email, string password)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            CreatedAt = DateTimeOffset.UtcNow
        };
        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
            return RegistrationOutcome.Failure(result.Errors.Select(error => error.Code));

        await signInManager.SignInAsync(user, isPersistent: false);
        return RegistrationOutcome.Success;
    }

    public Task LogoutAsync() => signInManager.SignOutAsync();
}
