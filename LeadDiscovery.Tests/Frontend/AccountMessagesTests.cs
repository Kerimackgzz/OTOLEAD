using System.ComponentModel.DataAnnotations;
using System.Globalization;
using LeadDiscovery.Web.ViewModels.Account;

namespace LeadDiscovery.Tests.Frontend;

public class AccountMessagesTests
{
    [Theory]
    [InlineData("PasswordTooShort")]
    [InlineData("PasswordRequiresDigit")]
    [InlineData("PasswordRequiresLower")]
    [InlineData("PasswordRequiresUpper")]
    [InlineData("PasswordRequiresNonAlphanumeric")]
    [InlineData("PasswordRequiresUniqueChars")]
    [InlineData("InvalidEmail")]
    [InlineData("InvalidUserName")]
    [InlineData("DuplicateEmail")]
    [InlineData("DuplicateUserName")]
    public void Known_identity_codes_map_to_turkish_text_without_the_raw_identity_description(string code)
    {
        var message = AccountMessages.FromIdentityCode(code);

        Assert.False(string.IsNullOrWhiteSpace(message));
        Assert.DoesNotContain("Passwords", message, StringComparison.Ordinal);
        Assert.DoesNotContain("must", message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("SomethingNew")]
    public void Unknown_codes_fall_back_to_the_neutral_registration_message(string? code)
    {
        Assert.Equal(AccountMessages.RegistrationFailed, AccountMessages.FromIdentityCode(code));
    }

    [Theory]
    [InlineData("DuplicateEmail")]
    [InlineData("DuplicateUserName")]
    public void Duplicate_account_codes_do_not_confirm_that_an_account_exists(string code)
    {
        var message = AccountMessages.FromIdentityCode(code);

        Assert.DoesNotContain("kayıtlı", message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("zaten", message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("mevcut", message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(AccountMessages.FromIdentityCode("DuplicateEmail"), AccountMessages.FromIdentityCode("DuplicateUserName"));
    }

    [Fact]
    public void Invalid_credentials_do_not_say_which_part_was_wrong()
    {
        Assert.Contains("E-posta veya parola", AccountMessages.InvalidCredentials, StringComparison.Ordinal);
    }

    [Fact]
    public void Password_requirements_text_matches_the_minimum_length_constant()
    {
        Assert.Contains(AccountMessages.MinPasswordLength.ToString(CultureInfo.InvariantCulture), AccountMessages.PasswordRequirements, StringComparison.Ordinal);
        Assert.Contains(AccountMessages.MinPasswordLength.ToString(CultureInfo.InvariantCulture), AccountMessages.FromIdentityCode("PasswordTooShort"), StringComparison.Ordinal);
    }
}

public class AccountViewModelTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void Login_requires_email_and_password_with_turkish_messages()
    {
        var results = Validate(new LoginViewModel());

        Assert.Contains(results, r => r.MemberNames.Contains("Email") && r.ErrorMessage == "E-posta adresini yazın.");
        Assert.Contains(results, r => r.MemberNames.Contains("Password") && r.ErrorMessage == "Parolayı yazın.");
    }

    [Fact]
    public void Login_rejects_a_malformed_email_and_accepts_a_good_one()
    {
        Assert.Contains(Validate(new LoginViewModel { Email = "yazim-hatasi", Password = "x" }), r => r.MemberNames.Contains("Email"));
        Assert.Empty(Validate(new LoginViewModel { Email = "ayse@ornek.test", Password = "x" }));
    }

    [Fact]
    public void Email_is_trimmed_so_pasted_spaces_do_not_fail_the_sign_in()
    {
        Assert.Equal("ayse@ornek.test", new LoginViewModel { Email = "  ayse@ornek.test \n" }.Email);
        Assert.Equal("ayse@ornek.test", new RegisterViewModel { Email = " ayse@ornek.test " }.Email);
    }

    [Fact]
    public void Register_enforces_length_and_confirmation_before_identity_is_called()
    {
        var tooShort = Validate(new RegisterViewModel { Email = "ayse@ornek.test", Password = "Kisa-1", ConfirmPassword = "Kisa-1" });
        Assert.Contains(tooShort, r => r.MemberNames.Contains("Password") && r.ErrorMessage == "Parola en az 10 karakter olmalı.");

        var mismatch = Validate(new RegisterViewModel { Email = "ayse@ornek.test", Password = "Yeterince-Uzun-1", ConfirmPassword = "Baska-Uzun-Parola-1" });
        Assert.Contains(mismatch, r => r.MemberNames.Contains("ConfirmPassword") && r.ErrorMessage == "Parolalar eşleşmiyor.");

        Assert.Empty(Validate(new RegisterViewModel { Email = "ayse@ornek.test", Password = "Yeterince-Uzun-1", ConfirmPassword = "Yeterince-Uzun-1" }));
    }

    [Fact]
    public void Register_caps_the_password_length()
    {
        var tooLong = new string('a', AccountMessages.MaxPasswordLength + 1);
        Assert.Contains(Validate(new RegisterViewModel { Email = "ayse@ornek.test", Password = tooLong, ConfirmPassword = tooLong }),
            r => r.MemberNames.Contains("Password") && r.ErrorMessage == "Parola en fazla 128 karakter olabilir.");
    }
}
