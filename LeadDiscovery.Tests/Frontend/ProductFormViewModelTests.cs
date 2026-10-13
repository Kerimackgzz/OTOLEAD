using System.ComponentModel.DataAnnotations;
using System.Globalization;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Campaigns;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;
using Microsoft.Extensions.Primitives;

namespace LeadDiscovery.Tests.Frontend;

public class ProductFormViewModelTests
{
    private static ProductFormViewModel Valid() => new()
    {
        Name = "PocketWise",
        Description = "Bütçe uygulaması",
        SalesModel = "B2C"
    };

    private static List<ValidationResult> Validate(ProductFormViewModel model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    private static bool HasError(List<ValidationResult> results, string member) =>
        results.Any(r => r.MemberNames.Contains(member));

    [Fact]
    public void Only_name_description_and_sales_model_are_required()
    {
        Assert.Empty(Validate(Valid()));
    }

    [Fact]
    public void Missing_required_fields_produce_turkish_messages()
    {
        var results = Validate(new ProductFormViewModel());

        Assert.Contains(results, r => r.ErrorMessage == "Ürün veya hizmet adını girin." && r.MemberNames.Contains("Name"));
        Assert.Contains(results, r => r.ErrorMessage == "Ürünü kısaca açıklayın." && r.MemberNames.Contains("Description"));
        Assert.Contains(results, r => r.ErrorMessage == "Satış modelini seçin." && r.MemberNames.Contains("SalesModel"));
    }

    [Theory]
    [InlineData("B2B", true)]
    [InlineData("B2C", true)]
    [InlineData("B2X", false)]
    [InlineData("b2b", false)]
    public void Sales_model_must_be_B2B_or_B2C(string value, bool valid)
    {
        var model = Valid();
        model.SalesModel = value;
        Assert.Equal(valid, !HasError(Validate(model), "SalesModel"));
    }

    [Fact]
    public void Max_price_below_min_price_is_rejected()
    {
        var model = Valid();
        model.MinPrice = 500;
        model.MaxPrice = 100;
        model.Currency = "EUR";

        var results = Validate(model);
        Assert.Contains(results, r => r.ErrorMessage == "En yüksek fiyat, en düşük fiyattan küçük olamaz." && r.MemberNames.Contains("MaxPrice"));
    }

    [Fact]
    public void Equal_min_and_max_price_are_allowed()
    {
        var model = Valid();
        model.MinPrice = 10;
        model.MaxPrice = 10;
        model.Currency = "GBP";
        Assert.Empty(Validate(model));
    }

    [Theory]
    [InlineData(10, null)]
    [InlineData(null, 10)]
    public void Any_price_requires_a_currency(int? min, int? max)
    {
        var model = Valid();
        model.MinPrice = min;
        model.MaxPrice = max;

        var results = Validate(model);
        Assert.Contains(results, r => r.ErrorMessage == "Fiyat girdiyseniz para birimini seçin." && r.MemberNames.Contains("Currency"));
    }

    [Fact]
    public void Negative_price_is_rejected()
    {
        var model = Valid();
        model.MinPrice = -1;
        model.Currency = "EUR";
        Assert.True(HasError(Validate(model), "MinPrice"));
    }

    [Fact]
    public void Too_many_target_industries_are_rejected()
    {
        var model = Valid();
        model.TargetIndustries = string.Join("\n", Enumerable.Range(1, 41).Select(i => $"Sektör {i}"));
        Assert.True(HasError(Validate(model), "TargetIndustries"));
    }

    [Theory]
    [InlineData("GB", true)]
    [InlineData("", true)]          // isteğe bağlı
    [InlineData(null, true)]
    [InlineData("gb", true)]        // geçerli kod gönderimde büyük harfe normalize edilir
    [InlineData("ZZ", false)]
    [InlineData("İngiltere", false)]
    [InlineData("GBR", false)]
    public void Country_is_an_optional_iso_alpha_2_code(string? value, bool valid)
    {
        var model = Valid();
        model.Country = value;
        Assert.Equal(valid, !HasError(Validate(model), "Country"));
    }

    [Theory]
    [InlineData("EUR", true)]
    [InlineData("gbp", true)]
    [InlineData("XZY", false)]
    [InlineData("", true)]
    [InlineData(null, true)]
    public void Currency_is_an_optional_real_iso_4217_code(string? value, bool valid)
    {
        var model = Valid();
        model.Currency = value;

        Assert.Equal(valid, !HasError(Validate(model), "Currency"));
    }

    [Fact]
    public void Field_length_limits_follow_the_v1_contract()
    {
        var model = Valid();
        model.Name = new string('a', 201);
        model.Description = new string('d', 4001);
        model.SolvedProblem = new string('s', 2001);
        model.Region = new string('r', 101);
        model.Notes = new string('n', 4001);
        model.CampaignName = new string('c', 201);

        var results = Validate(model);

        foreach (var member in new[] { "Name", "Description", "SolvedProblem", "Region", "Notes", "CampaignName" })
            Assert.True(HasError(results, member), member);

        model.Name = new string('a', 200);
        model.Description = new string('d', 4000);
        model.SolvedProblem = new string('s', 2000);
        model.Region = new string('r', 100);
        model.Notes = new string('n', 4000);
        model.CampaignName = new string('c', 200);
        Assert.Empty(Validate(model));
    }

    [Theory]
    [InlineData(null, "PocketWise")]
    [InlineData("", "PocketWise")]
    [InlineData("   ", "PocketWise")]
    [InlineData("  Yaz kampanyası ", "Yaz kampanyası")]
    public void Campaign_name_defaults_to_the_product_name(string? campaignName, string expected)
    {
        var model = Valid();
        model.CampaignName = campaignName;
        Assert.Equal(expected, model.EffectiveCampaignName);
    }

    [Fact]
    public void ToWriteDto_always_sends_every_field_with_null_for_empty_optional_ones()
    {
        var dto = Valid().ToWriteDto();

        Assert.Null(dto.SolvedProblem);
        Assert.Null(dto.Country);
        Assert.Null(dto.Region);
        Assert.Null(dto.MinPrice);
        Assert.Null(dto.MaxPrice);
        Assert.Null(dto.Currency);
        Assert.Null(dto.Notes);
        Assert.NotNull(dto.TargetIndustries);       // v1: zorunlu dizi, boş olabilir
        Assert.Empty(dto.TargetIndustries);
        Assert.Equal(11, typeof(ProductWriteDto).GetProperties().Length);
        Assert.Null(typeof(ProductWriteDto).GetProperty("IsMock"));       // ürün kullanıcı girdisidir: sahte isMock yok
    }

    [Fact]
    public void ToWriteDto_trims_normalizes_and_splits_industries()
    {
        var model = new ProductFormViewModel
        {
            Name = "  PocketWise  ",
            Description = " açıklama ",
            SalesModel = "B2C",
            Country = "gb",
            Currency = "gbp",
            MinPrice = 0,
            MaxPrice = 12.5m,
            TargetIndustries = "Kişisel finans\r\n kişisel FİNANS \nDijital bankacılık\n\n"
        };

        var dto = model.ToWriteDto();

        Assert.Equal("PocketWise", dto.Name);
        Assert.Equal("açıklama", dto.Description);
        Assert.Equal("GB", dto.Country);
        Assert.Equal("GBP", dto.Currency);
        Assert.Equal(12.5m, dto.MaxPrice);
        Assert.Equal(new[] { "Kişisel finans", "Dijital bankacılık" }, dto.TargetIndustries);
    }

    [Fact]
    public void FromDto_round_trips_and_marks_edit_mode()
    {
        var dto = new ProductDto(
            DemoIds.FintechProduct, "PocketWise", "Açıklama", null, "GB", null, 1m, 2m, "EUR", "B2C", ["A", "B"], null,
            DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);
        var model = ProductFormViewModel.FromDto(DemoIds.FintechCampaign, dto);

        Assert.True(model.IsEdit);
        Assert.Equal(DemoIds.FintechCampaign, model.CampaignId);
        Assert.Equal("A\nB", model.TargetIndustries);
        Assert.Equal(2, model.MaxPrice);
        Assert.Equal("GB", model.Country);
    }
}

public class InvariantDecimalModelBinderTests
{
    private static async Task<(ModelBindingResult Result, ModelStateDictionary State)> Bind(string? raw, string culture = "tr-TR")
    {
        var values = new Dictionary<string, StringValues>();
        if (raw is not null) values["MinPrice"] = raw;

        var context = new DefaultModelBindingContext
        {
            ModelName = "MinPrice",
            ModelState = new ModelStateDictionary(),
            ValueProvider = new QueryStringValueProvider(BindingSource.Query, new QueryCollection(values), CultureInfo.GetCultureInfo(culture))
        };

        await new InvariantDecimalModelBinder().BindModelAsync(context);
        return (context.Result, context.ModelState);
    }

    [Theory]
    [InlineData("1500.50", 1500.50)]
    [InlineData("1500,50", 1500.50)]     // tek virgül ondalık ayracıdır
    [InlineData("1,500.50", 1500.50)]    // ikisi birden: virgül binlik
    [InlineData("0", 0)]
    [InlineData("12", 12)]
    [InlineData(" 12.5 ", 12.5)]
    public async Task Parses_prices_independent_of_server_culture(string raw, double expected)
    {
        var (result, state) = await Bind(raw, "tr-TR");

        Assert.True(result.IsModelSet);
        Assert.Equal((decimal)expected, (decimal?)result.Model);
        Assert.Equal(0, state.ErrorCount);
    }

    [Fact]
    public async Task Empty_input_binds_to_null_without_error()
    {
        var (result, state) = await Bind("");

        Assert.True(result.IsModelSet);
        Assert.Null(result.Model);
        Assert.Equal(0, state.ErrorCount);
    }

    [Fact]
    public async Task Missing_key_is_left_unbound()
    {
        var (result, _) = await Bind(null);
        Assert.False(result.IsModelSet);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("12.3.4")]
    [InlineData("1e")]
    public async Task Invalid_input_adds_turkish_error(string raw)
    {
        var (result, state) = await Bind(raw);

        Assert.False(result.IsModelSet);
        Assert.Contains(state["MinPrice"]!.Errors, e => e.ErrorMessage == "Geçerli bir sayı girin.");
    }
}
