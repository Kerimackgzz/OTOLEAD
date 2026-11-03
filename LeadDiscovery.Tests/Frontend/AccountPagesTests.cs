using System.Globalization;
using System.Net;
using System.Security.Claims;
using AngleSharp.Dom;
using LeadDiscovery.Tests.Frontend.Hosting;
using LeadDiscovery.Web.ViewModels.Account;
using Microsoft.AspNetCore.Builder;

namespace LeadDiscovery.Tests.Frontend;

public class AnonymousAccountHostFixture : FrontendHostFixture
{
}

public class SignedInAccountHostFixture : FrontendHostFixture
{
    // Etiket içeren ad: üst çubukta HTML-encode edildiğini sınar.
    public const string UserName = "a<b>yse@ornek.test";

    protected override void ConfigureApp(WebApplication app) =>
        app.Use(async (context, next) =>
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, UserName)], "Test"));
            await next();
        });
}

/// <summary>
/// Giriş, kayıt ve erişim reddedildi sayfalarının çıktısı (#21 AUTH-01, Frontend tarafı). Referans controller yalnızca model
/// durumunu simüle eder; <b>gerçek</b> giriş/kayıt/kilitlenme/returnUrl akışı Agent 2'nin controller PR'ında sınanır.
/// </summary>
public sealed class AccountPagesTests : IClassFixture<AnonymousAccountHostFixture>
{
    private readonly AnonymousAccountHostFixture _fixture;

    public AccountPagesTests(AnonymousAccountHostFixture fixture) => _fixture = fixture;

    private HttpClient Client() => _fixture.CreateClient();

    private static Dictionary<string, string> LoginFields(string email = "ayse@ornek.test", string password = "Yanlis-Parola-1") => new()
    {
        ["Email"] = email,
        ["Password"] = password
    };

    public static TheoryData<string> Pages() => new()
    {
        "/account/login",
        "/account/login?returnUrl=%2Fcampaigns%2Fcmp-demo-fintech",
        "/account/register",
        "/account/access-denied"
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Account_pages_pass_the_accessibility_and_structure_audit(string url)
    {
        PageAudit.AssertAll(await Client().GetDocumentAsync(url), url);
    }

    [Fact]
    public async Task Login_form_has_named_typed_fields_and_an_antiforgery_token()
    {
        var doc = await Client().GetDocumentAsync("/account/login");

        Assert.Equal("Giriş yap", doc.QuerySelector("h1")!.TextContent.Trim());
        var form = doc.QuerySelector("main form")!;
        Assert.Equal("post", form.GetAttribute("method"));
        Assert.Equal("/account/login", form.GetAttribute("action"));
        Assert.NotNull(form.QuerySelector("input[name=__RequestVerificationToken]"));

        var email = form.QuerySelector("input[name=Email]")!;
        Assert.Equal("email", email.GetAttribute("type"));
        Assert.Equal("username", email.GetAttribute("autocomplete"));
        Assert.Equal("E-posta", form.QuerySelector($"label[for='{email.Id}']")!.TextContent.Trim());

        var password = form.QuerySelector("input[name=Password]")!;
        Assert.Equal("password", password.GetAttribute("type"));
        Assert.Equal("current-password", password.GetAttribute("autocomplete"));

        Assert.Equal("checkbox", form.QuerySelector("input[name=RememberMe]")!.GetAttribute("type"));
        Assert.Equal("Giriş yap", form.QuerySelector("button[type=submit]")!.TextContent.Trim());
    }

    [Fact]
    public async Task Login_offers_registration_and_register_offers_login()
    {
        var login = await Client().GetDocumentAsync("/account/login?returnUrl=%2Fcampaigns");
        Assert.NotNull(login.QuerySelector("main a[href^='/account/register']"));

        var register = await Client().GetDocumentAsync("/account/register");
        Assert.NotNull(register.QuerySelector("main a[href^='/account/login']"));
    }

    [Fact]
    public async Task Empty_login_shows_turkish_field_errors_linked_to_their_fields()
    {
        var response = await Client().PostFormAsync("/account/login", "/account/login", new Dictionary<string, string> { ["Email"] = "", ["Password"] = "" });
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = doc.QuerySelector("main .validation-summary-errors")!;
        Assert.Contains("E-posta adresini yazın.", summary.TextContent, StringComparison.Ordinal);
        Assert.Contains("Parolayı yazın.", summary.TextContent, StringComparison.Ordinal);
        Assert.Equal("alert", summary.GetAttribute("role"));

        foreach (var field in new[] { "Email", "Password" })
        {
            var input = doc.QuerySelector($"main input[name={field}]")!;
            Assert.Contains("input-validation-error", input.ClassName, StringComparison.Ordinal);
            var error = doc.GetElementById($"{field}-error")!;
            Assert.Contains(error.Id, input.GetAttribute("aria-describedby")!.Split(' '));
            Assert.False(string.IsNullOrWhiteSpace(error.TextContent));
        }
    }

    [Fact]
    public async Task Failed_login_shows_the_generic_message_keeps_the_email_and_never_echoes_the_password()
    {
        var response = await Client().PostFormAsync("/account/login", "/account/login", LoginFields(password: "Gizli-Parola-123"));
        var html = await response.Content.ReadAsStringAsync();
        var doc = await HtmlClient.ParseHtmlAsync(html);

        Assert.Contains(AccountMessages.InvalidCredentials, doc.QuerySelector("main .validation-summary-errors")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("ayse@ornek.test", doc.QuerySelector("main input[name=Email]")!.GetAttribute("value"));
        Assert.True(string.IsNullOrEmpty(doc.QuerySelector("main input[name=Password]")!.GetAttribute("value")));
        Assert.DoesNotContain("Gizli-Parola-123", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Locked_out_message_is_shown_in_the_error_summary()
    {
        var response = await Client().PostFormAsync("/account/login", "/account/login", LoginFields(email: "kilitli@ornek.test"));
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Contains(AccountMessages.LockedOut, doc.QuerySelector("main .validation-summary-errors")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Return_url_is_carried_in_a_hidden_field_and_html_encoded()
    {
        const string hostile = "\"><script>alert(1)</script>";
        var response = await Client().GetAsync(new Uri("/account/login?returnUrl=" + Uri.EscapeDataString(hostile), UriKind.Relative));
        var html = await response.Content.ReadAsStringAsync();
        var doc = await HtmlClient.ParseHtmlAsync(html);

        Assert.Equal(hostile, doc.QuerySelector("main input[name=ReturnUrl]")!.GetAttribute("value"));
        Assert.Empty(doc.QuerySelectorAll("main script"));
        Assert.DoesNotContain("<script>alert(1)</script>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Register_form_explains_the_password_rules_and_asks_for_confirmation()
    {
        var doc = await Client().GetDocumentAsync("/account/register");

        Assert.Equal("Kayıt ol", doc.QuerySelector("h1")!.TextContent.Trim());
        var password = doc.QuerySelector("main input[name=Password]")!;
        Assert.Equal("new-password", password.GetAttribute("autocomplete"));
        var hint = doc.GetElementById("Password-hint")!;
        Assert.Contains(password.GetAttribute("aria-describedby")!.Split(' '), id => id == hint.Id);
        Assert.Equal(AccountMessages.PasswordRequirements, hint.TextContent.Trim());

        var confirm = doc.QuerySelector("main input[name=ConfirmPassword]")!;
        Assert.Equal("password", confirm.GetAttribute("type"));
        Assert.Equal("new-password", confirm.GetAttribute("autocomplete"));
    }

    [Theory]
    [InlineData("/account/login", new[] { "Password" })]
    [InlineData("/account/register", new[] { "Password", "ConfirmPassword" })]
    public async Task Password_fields_offer_a_show_button_that_stays_hidden_without_script(string url, string[] fields)
    {
        var doc = await Client().GetDocumentAsync(url);

        foreach (var field in fields)
        {
            var input = doc.QuerySelector($"main input[name={field}]")!;
            Assert.Equal("password", input.GetAttribute("type"));
            var toggle = doc.QuerySelector($"main button[data-password-toggle={input.Id}]")!;
            Assert.Equal("button", toggle.GetAttribute("type"));
            Assert.Equal("false", toggle.GetAttribute("aria-pressed"));
            Assert.True(toggle.HasAttribute("hidden"));
            Assert.Equal("Göster", toggle.TextContent.Trim());
        }
    }

    [Fact]
    public async Task Register_lists_each_password_rule_for_the_live_checklist()
    {
        var doc = await Client().GetDocumentAsync("/account/register");

        var list = doc.QuerySelector("main [data-password-rules=Password]")!;
        Assert.True(list.HasAttribute("hidden"));
        var rules = list.QuerySelectorAll("[data-rule]").Select(item => item.GetAttribute("data-rule")).ToArray();
        Assert.Equal(new[] { "length", "upper", "lower", "digit", "symbol" }, rules);
        Assert.Equal(
            AccountMessages.MinPasswordLength.ToString(CultureInfo.InvariantCulture),
            list.QuerySelector("[data-rule=length]")!.GetAttribute("data-min"));

        // Every rule in the markup has a checker in app.js.
        var script = await File.ReadAllTextAsync(TestSupport.WebFile("wwwroot/js/app.js"));
        Assert.All(rules, rule => Assert.Contains($"{rule}: function", script, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Register_short_password_and_mismatch_are_reported_per_field()
    {
        var fields = new Dictionary<string, string>
        {
            ["Email"] = "ayse@ornek.test",
            ["Password"] = "Kisa-1",
            ["ConfirmPassword"] = "Baska-1"
        };
        var response = await Client().PostFormAsync("/account/register", "/account/register", fields);
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Contains("Parola en az 10 karakter olmalı.", doc.GetElementById("Password-error")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("Parolalar eşleşmiyor.", doc.GetElementById("ConfirmPassword-error")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Register_shows_identity_failures_as_turkish_messages_without_confirming_an_account_exists()
    {
        var fields = new Dictionary<string, string>
        {
            ["Email"] = "ayse@ornek.test",
            ["Password"] = "Yeterince-Uzun-1",
            ["ConfirmPassword"] = "Yeterince-Uzun-1"
        };
        var response = await Client().PostFormAsync("/account/register", "/account/register", fields);
        var summary = (await HtmlClient.ParseAsync(response)).QuerySelector("main .validation-summary-errors")!;

        Assert.Contains(AccountMessages.FromIdentityCode("DuplicateEmail"), summary.TextContent, StringComparison.Ordinal);
        Assert.Contains(AccountMessages.FromIdentityCode("PasswordRequiresUpper"), summary.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("zaten", summary.TextContent, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Access_denied_explains_and_offers_a_way_out_without_a_form()
    {
        var doc = await Client().GetDocumentAsync("/account/access-denied");

        var state = doc.QuerySelector("main .state")!;
        Assert.Equal("Bu sayfaya erişiminiz yok", doc.QuerySelector("h1")!.TextContent.Trim());
        Assert.Contains("çıkış yapıp", state.TextContent, StringComparison.Ordinal);
        Assert.NotNull(state.QuerySelector("a[href='/campaigns']"));
        Assert.Empty(doc.QuerySelectorAll("main form"));
    }

    [Fact]
    public async Task Anonymous_users_see_a_sign_in_link_and_no_sign_out_form()
    {
        var doc = await Client().GetDocumentAsync("/account/access-denied");

        var account = doc.QuerySelector("header .app-account")!;
        Assert.Equal("/account/login", account.QuerySelector("a")!.GetAttribute("href"));
        Assert.Empty(account.QuerySelectorAll("form"));
    }

    [Fact]
    public async Task Account_pages_load_their_own_stylesheet_only_where_needed()
    {
        var login = await Client().GetDocumentAsync("/account/login");
        Assert.Contains(login.QuerySelectorAll("link[rel=stylesheet]"), l => l.GetAttribute("href")!.Contains("/css/auth.css", StringComparison.Ordinal));

        var denied = await Client().GetDocumentAsync("/account/access-denied");
        Assert.DoesNotContain(denied.QuerySelectorAll("link[rel=stylesheet]"), l => l.GetAttribute("href")!.Contains("/css/auth.css", StringComparison.Ordinal));
    }
}

public sealed class SignedInLayoutTests : IClassFixture<SignedInAccountHostFixture>
{
    private readonly SignedInAccountHostFixture _fixture;

    public SignedInLayoutTests(SignedInAccountHostFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Signed_in_users_see_their_name_encoded_and_a_post_only_sign_out_with_antiforgery()
    {
        var doc = await _fixture.CreateClient().GetDocumentAsync("/account/access-denied");

        var account = doc.QuerySelector("header .app-account")!;
        Assert.Equal(SignedInAccountHostFixture.UserName, account.QuerySelector(".app-account__name")!.TextContent);
        Assert.Empty(account.QuerySelectorAll("b"));   // etiket olarak yorumlanmadı

        var form = account.QuerySelector("form")!;
        Assert.Equal("post", form.GetAttribute("method"));
        Assert.Equal("/account/logout", form.GetAttribute("action"));
        Assert.NotNull(form.QuerySelector("input[name=__RequestVerificationToken]"));
        Assert.Equal("Çıkış", form.QuerySelector("button[type=submit]")!.TextContent.Trim());
        Assert.Null(account.QuerySelector("a[href='/account/login']"));
    }

    [Fact]
    public async Task Signed_in_pages_still_pass_the_audit()
    {
        PageAudit.AssertAll(await _fixture.CreateClient().GetDocumentAsync("/account/access-denied"), "/account/access-denied");
    }
}
