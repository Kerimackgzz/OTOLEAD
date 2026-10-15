namespace LeadDiscovery.Application.Account;

/// <summary>Outcome of a password sign-in. Every non-success except lockout is deliberately indistinguishable.</summary>
public enum LoginOutcome
{
    Succeeded,
    InvalidCredentials,
    LockedOut
}

/// <summary>
/// Outcome of a registration. <see cref="ErrorCodes"/> are stable identity error codes (never the raw,
/// English identity descriptions) that the web layer maps to user-facing text.
/// </summary>
public sealed record RegistrationOutcome(bool Succeeded, IReadOnlyList<string> ErrorCodes)
{
    public static RegistrationOutcome Success { get; } = new(true, []);

    public static RegistrationOutcome Failure(IEnumerable<string> codes) => new(false, codes.Distinct().ToArray());
}

public interface IAccountService
{
    Task<LoginOutcome> LoginAsync(string email, string password, bool rememberMe);

    /// <summary>Creates the account and, on success, signs the new user in with a session cookie.</summary>
    Task<RegistrationOutcome> RegisterAsync(string email, string password);

    Task LogoutAsync();
}
