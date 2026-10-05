using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace LeadDiscovery.Web.ViewModels.Campaigns;

/// <summary>
/// Fiyat alanları için sunucu kültüründen bağımsız ondalık bağlayıcı. Tarayıcılar type="number"
/// alanını her zaman "1500.50" biçiminde gönderir; Türkçe kültürlü bir sunucuda varsayılan bağlayıcı
/// bunu yanlış okurdu. Tek virgül ondalık ayracı sayılır ("1500,50").
/// </summary>
public sealed class InvariantDecimalModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        ArgumentNullException.ThrowIfNull(bindingContext);

        var result = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (result == ValueProviderResult.None) return Task.CompletedTask;

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, result);

        var raw = result.FirstValue?.Trim().Replace(" ", string.Empty);
        if (string.IsNullOrEmpty(raw))
        {
            bindingContext.Result = ModelBindingResult.Success(null);
            return Task.CompletedTask;
        }

        if (raw.Contains(',') && !raw.Contains('.')) raw = raw.Replace(',', '.');

        if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
        {
            bindingContext.Result = ModelBindingResult.Success(value);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "Geçerli bir sayı girin.");
            bindingContext.Result = ModelBindingResult.Failed();
        }

        return Task.CompletedTask;
    }
}
