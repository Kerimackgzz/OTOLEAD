using System.ComponentModel.DataAnnotations;

namespace LeadDiscovery.Web.ViewModels.Account;

/// <summary>Kayıt formu. <c>ApplicationUser</c> yalnızca e-posta taşıdığı için ek alan yoktur.</summary>
public sealed class RegisterViewModel
{
    private string _email = string.Empty;

    [Required(ErrorMessage = "E-posta adresini yazın.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi yazın.")]
    public string Email
    {
        get => _email;
        set => _email = value?.Trim() ?? string.Empty;
    }

    [Required(ErrorMessage = "Bir parola belirleyin.")]
    [MinLength(AccountMessages.MinPasswordLength, ErrorMessage = "Parola en az 10 karakter olmalı.")]
    [MaxLength(AccountMessages.MaxPasswordLength, ErrorMessage = "Parola en fazla 128 karakter olabilir.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Parolayı tekrar yazın.")]
    [Compare(nameof(Password), ErrorMessage = "Parolalar eşleşmiyor.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;

    /// <summary>Bkz. <see cref="LoginViewModel.ReturnUrl"/>.</summary>
    public string? ReturnUrl { get; set; }
}
