using System.ComponentModel.DataAnnotations;

namespace LeadDiscovery.Web.ViewModels.Account;

/// <summary>Giriş formu. Alan adları <c>docs/agents/frontend-reference/AccountController.cs.txt</c> sözleşmesinin parçasıdır.</summary>
public sealed class LoginViewModel
{
    private string _email = string.Empty;

    [Required(ErrorMessage = "E-posta adresini yazın.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi yazın.")]
    public string Email
    {
        get => _email;
        set => _email = value?.Trim() ?? string.Empty;
    }

    [Required(ErrorMessage = "Parolayı yazın.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }

    /// <summary>
    /// Giriş sonrası dönülecek yer. Görünüm bunu yalnızca HTML-encode ederek taşır; yönlendirmeden önce
    /// <c>Url.IsLocalUrl</c> ile doğrulamak controller'ın sorumluluğudur (open redirect yasak).
    /// </summary>
    public string? ReturnUrl { get; set; }
}
