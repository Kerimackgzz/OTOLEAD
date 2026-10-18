using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using LeadDiscovery.Infrastructure.Persistence;
using LeadDiscovery.Web.ViewModels.Account;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace LeadDiscovery.Tests.Web;

/// <summary>Real Identity store, real cookie authentication and the production authorization policy.</summary>
internal sealed class AuthWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"auth-tests-{Guid.NewGuid():N}";

    public LogSink Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ResearchJobs:Worker:Enabled", "false");
        builder.ConfigureLogging(logging =>
        {
            logging.ClearProviders();
            logging.SetMinimumLevel(LogLevel.Trace);
            logging.AddProvider(Logs);
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<AppDbContext>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));
        });
    }

    public HttpClient NewClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    internal sealed class LogSink : ILoggerProvider
    {
        private readonly List<string> _entries = [];

        public IReadOnlyList<string> Entries
        {
            get
            {
                lock (_entries)
                    return _entries.ToArray();
            }
        }

        public ILogger CreateLogger(string categoryName) => new Sink(this);

        public void Dispose()
        {
        }

        private sealed class Sink(LogSink owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                var text = formatter(state, exception) + exception;
                lock (owner._entries)
                    owner._entries.Add(text);
            }
        }
    }
}

public sealed partial class AccountFlowTests
{
    private const string StrongPassword = "Str0ng!Passw0rd";

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();

    [Fact]
    public async Task LoginRegisterAndAccessDeniedPagesAreAnonymousAndCarryAntiforgeryTokens()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var client = factory.NewClient();

        foreach (var path in new[] { "/account/login", "/account/register" })
        {
            using var response = await client.GetAsync(path);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Matches(TokenPattern(), body);
            Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
        }

        using var denied = await client.GetAsync("/account/access-denied");
        Assert.Equal(HttpStatusCode.OK, denied.StatusCode);
    }

    [Fact]
    public async Task StaticAssetsOfTheAuthPagesAreServedWithoutSignIn()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var client = factory.NewClient();

        foreach (var path in new[] { "/css/auth.css", "/js/app.js", "/css/base.css" })
        {
            using var asset = await client.GetAsync(path);
            Assert.True(asset.StatusCode == HttpStatusCode.OK, $"{path} -> {(int)asset.StatusCode}");
            Assert.Null(asset.Headers.Location);
        }
    }

    [Fact]
    public async Task RegisterCreatesHashedAccountSignsInAndOpensTheApi()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var client = factory.NewClient();
        var email = NewEmail();

        using var response = await PostAsync(client, "/account/register", new()
        {
            ["Email"] = email,
            ["Password"] = StrongPassword,
            ["ConfirmPassword"] = StrongPassword
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/campaigns", response.Headers.Location?.OriginalString);
        Assert.True(HasAuthCookie(response));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var user = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
                .FindByEmailAsync(email);
            Assert.NotNull(user);
            Assert.NotEqual(StrongPassword, user.PasswordHash);
            Assert.DoesNotContain(StrongPassword, user.PasswordHash, StringComparison.Ordinal);
        }

        using var api = await client.GetAsync("/api/v1/products");
        Assert.Equal(HttpStatusCode.OK, api.StatusCode);
    }

    [Fact]
    public async Task RegisterRejectsWeakPasswordAndInvalidFormWithTurkishMessagesAndNoSession()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var client = factory.NewClient();
        var email = NewEmail();

        using var weak = await PostAsync(client, "/account/register", new()
        {
            ["Email"] = email,
            ["Password"] = "alllowercase1!",
            ["ConfirmPassword"] = "alllowercase1!"
        });
        var weakBody = Decode(await weak.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, weak.StatusCode);
        Assert.Contains(AccountMessages.FromIdentityCode("PasswordRequiresUpper"), weakBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Passwords must have", weakBody, StringComparison.Ordinal);
        Assert.False(HasAuthCookie(weak));

        using var mismatch = await PostAsync(client, "/account/register", new()
        {
            ["Email"] = email,
            ["Password"] = StrongPassword,
            ["ConfirmPassword"] = "Different1!Password"
        });
        Assert.Equal(HttpStatusCode.OK, mismatch.StatusCode);
        Assert.Contains("Parolalar eşleşmiyor.", Decode(await mismatch.Content.ReadAsStringAsync()), StringComparison.Ordinal);

        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.ToListAsync());
    }

    [Fact]
    public async Task RegisteringAnExistingEmailIsRejectedWithANeutralMessage()
    {
        await using var factory = new AuthWebApplicationFactory();
        var email = NewEmail();
        using (var first = factory.NewClient())
        {
            using var created = await PostAsync(first, "/account/register", new()
            {
                ["Email"] = email,
                ["Password"] = StrongPassword,
                ["ConfirmPassword"] = StrongPassword
            });
            Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        }

        using var second = factory.NewClient();
        using var duplicate = await PostAsync(second, "/account/register", new()
        {
            ["Email"] = email.ToUpperInvariant(),
            ["Password"] = StrongPassword,
            ["ConfirmPassword"] = StrongPassword
        });
        var body = Decode(await duplicate.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.False(HasAuthCookie(duplicate));
        Assert.Contains(AccountMessages.FromIdentityCode("DuplicateEmail"), body, StringComparison.Ordinal);
        Assert.DoesNotContain("already", body, StringComparison.OrdinalIgnoreCase);
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Single(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.ToListAsync());
    }

    [Fact]
    public async Task LoginSucceedsAndHonoursOnlyLocalReturnUrls()
    {
        await using var factory = new AuthWebApplicationFactory();
        var email = await RegisterAsync(factory);

        var cases = new (string? ReturnUrl, string Expected)[]
        {
            (null, "/campaigns"),
            ("/campaigns/42?tab=leads", "/campaigns/42?tab=leads"),
            ("https://evil.example/phish", "/campaigns"),
            ("//evil.example/phish", "/campaigns"),
            ("/\\evil.example", "/campaigns"),
            ("javascript:alert(1)", "/campaigns"),
            ("", "/campaigns")
        };
        foreach (var (returnUrl, expected) in cases)
        {
            using var client = factory.NewClient();
            var fields = new Dictionary<string, string>
            {
                ["Email"] = email,
                ["Password"] = StrongPassword,
                ["ReturnUrl"] = returnUrl ?? string.Empty
            };
            using var response = await PostAsync(client, "/account/login", fields);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal(expected, response.Headers.Location?.OriginalString);
            Assert.True(HasAuthCookie(response));
        }
    }

    [Fact]
    public async Task FailedLoginGivesTheSameMessageForWrongPasswordAndUnknownAccount()
    {
        await using var factory = new AuthWebApplicationFactory();
        var email = await RegisterAsync(factory);
        using var client = factory.NewClient();

        using var wrongPassword = await PostAsync(client, "/account/login", new()
        {
            ["Email"] = email,
            ["Password"] = "Wrong!Passw0rd1"
        });
        using var unknown = await PostAsync(client, "/account/login", new()
        {
            ["Email"] = NewEmail(),
            ["Password"] = StrongPassword
        });
        var wrongBody = Decode(await wrongPassword.Content.ReadAsStringAsync());
        var unknownBody = Decode(await unknown.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.False(HasAuthCookie(wrongPassword));
        Assert.False(HasAuthCookie(unknown));
        Assert.Contains(AccountMessages.InvalidCredentials, wrongBody, StringComparison.Ordinal);
        Assert.Contains(AccountMessages.InvalidCredentials, unknownBody, StringComparison.Ordinal);
        Assert.DoesNotContain(AccountMessages.LockedOut, wrongBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RepeatedFailuresLockTheAccountEvenForTheCorrectPassword()
    {
        await using var factory = new AuthWebApplicationFactory();
        var email = await RegisterAsync(factory);
        using var client = factory.NewClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var failure = await PostAsync(client, "/account/login", new()
            {
                ["Email"] = email,
                ["Password"] = "Wrong!Passw0rd1"
            });
            Assert.Equal(HttpStatusCode.OK, failure.StatusCode);
        }

        using var locked = await PostAsync(client, "/account/login", new()
        {
            ["Email"] = email,
            ["Password"] = StrongPassword
        });
        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        Assert.False(HasAuthCookie(locked));
        Assert.Contains(AccountMessages.LockedOut, Decode(await locked.Content.ReadAsStringAsync()), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PostWithoutAntiforgeryTokenIsRejected()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var client = factory.NewClient();

        foreach (var path in new[] { "/account/login", "/account/register", "/account/logout" })
        {
            using var response = await client.PostAsync(
                path,
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["Email"] = NewEmail(),
                    ["Password"] = StrongPassword,
                    ["ConfirmPassword"] = StrongPassword
                }));

            // Anonymous logout is challenged before the antiforgery check; the others fail it with 400.
            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.False(HasAuthCookie(response));
        }

        using var login = await client.PostAsync(
            "/account/login",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["Email"] = "a@b.c", ["Password"] = "x" }));
        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
    }

    [Fact]
    public async Task LogoutAcceptsOnlyPostWithAntiforgeryAndEndsTheSession()
    {
        await using var factory = new AuthWebApplicationFactory();
        var email = await RegisterAsync(factory);
        using var client = factory.NewClient();
        using (var login = await PostAsync(client, "/account/login", new()
        {
            ["Email"] = email,
            ["Password"] = StrongPassword
        }))
        {
            Assert.True(HasAuthCookie(login));
        }

        using (var getLogout = await client.GetAsync("/account/logout"))
        {
            Assert.True(getLogout.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound);
        }

        using var stillSignedIn = await client.GetAsync("/api/v1/products");
        Assert.Equal(HttpStatusCode.OK, stillSignedIn.StatusCode);

        using var withoutToken = await client.PostAsync("/account/logout", new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
        using (var stillOk = await client.GetAsync("/api/v1/products"))
        {
            Assert.Equal(HttpStatusCode.OK, stillOk.StatusCode);
        }

        // The signed-in layout renders the logout form, which carries the antiforgery token.
        var token = await ReadTokenAsync(client, "/account/login");
        using var logout = await client.PostAsync(
            "/account/logout",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.Equal("/account/login", logout.Headers.Location?.OriginalString);

        using var afterLogout = await client.GetAsync("/api/v1/products");
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
        Assert.Null(afterLogout.Headers.Location);
        Assert.Equal("application/problem+json", afterLogout.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task AnotherRealUsersProductLooksLikeAnUnknownResource()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var alice = factory.NewClient();
        using var bob = factory.NewClient();
        foreach (var client in new[] { alice, bob })
        {
            using var registered = await PostAsync(client, "/account/register", new()
            {
                ["Email"] = NewEmail(),
                ["Password"] = StrongPassword,
                ["ConfirmPassword"] = StrongPassword
            });
            Assert.Equal(HttpStatusCode.Redirect, registered.StatusCode);
        }

        using var tokenResponse = await alice.GetAsync("/api/v1/security/csrf-token");
        var csrf = (await tokenResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("requestToken").GetString()!;
        using var create = new HttpRequestMessage(HttpMethod.Post, "/api/v1/products")
        {
            Content = JsonContent.Create(new
            {
                name = "Alice product",
                description = "Private",
                solvedProblem = (string?)null,
                country = (string?)null,
                region = (string?)null,
                minPrice = (decimal?)null,
                maxPrice = (decimal?)null,
                currency = (string?)null,
                salesModel = "B2B",
                targetIndustries = Array.Empty<string>(),
                notes = (string?)null
            })
        };
        create.Headers.Add("X-CSRF-TOKEN", csrf);
        using var created = await alice.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var productId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var own = await alice.GetAsync($"/api/v1/products/{productId}");
        using var foreign = await bob.GetAsync($"/api/v1/products/{productId}");
        using var unknown = await bob.GetAsync($"/api/v1/products/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task AnonymousApiCallsStillReturn401WithoutRedirect()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var client = factory.NewClient();

        using var response = await client.GetAsync("/api/v1/campaigns");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task EmailsAndPasswordsAreNeverWrittenToLogs()
    {
        await using var factory = new AuthWebApplicationFactory();
        var email = NewEmail();
        var localPart = email[..email.IndexOf('@', StringComparison.Ordinal)];
        using var client = factory.NewClient();
        using (var registered = await PostAsync(client, "/account/register", new()
        {
            ["Email"] = email,
            ["Password"] = StrongPassword,
            ["ConfirmPassword"] = StrongPassword
        }))
        {
            Assert.Equal(HttpStatusCode.Redirect, registered.StatusCode);
        }

        using var other = factory.NewClient();
        for (var attempt = 0; attempt < 6; attempt++)
        {
            using var failed = await PostAsync(other, "/account/login", new()
            {
                ["Email"] = email,
                ["Password"] = "Wrong!Passw0rd1"
            });
        }

        using var good = factory.NewClient();
        using var ok = await PostAsync(good, "/account/login", new()
        {
            ["Email"] = email,
            ["Password"] = StrongPassword
        });

        Assert.NotEmpty(factory.Logs.Entries);
        foreach (var entry in factory.Logs.Entries)
        {
            Assert.DoesNotContain(localPart, entry, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(StrongPassword, entry, StringComparison.Ordinal);
            Assert.DoesNotContain("Wrong!Passw0rd1", entry, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EveryPostActionRequiresAnAntiforgeryTokenAndOnlyPublicPagesAreAnonymous()
    {
        var actions = typeof(Program).Assembly.GetType("LeadDiscovery.Web.Controllers.AccountController")!
            .GetMethods()
            .Where(method => method.DeclaringType!.Name == "AccountController")
            .ToArray();

        var posts = actions.Where(method => method.GetCustomAttributes(typeof(HttpPostAttribute), true).Length > 0).ToArray();
        Assert.Equal(3, posts.Length);
        Assert.All(posts, method => Assert.NotEmpty(method.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true)));

        var logout = actions.Single(method => method.Name == "Logout");
        Assert.Empty(logout.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), true));
    }

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.test";

    private static string Decode(string html) => WebUtility.HtmlDecode(html);

    private static bool HasAuthCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
        && values.Any(value => value.StartsWith(".AspNetCore.Identity.Application=", StringComparison.Ordinal)
            && !value.StartsWith(".AspNetCore.Identity.Application=;", StringComparison.Ordinal)
            && !value.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase));

    private static async Task<string> ReadTokenAsync(HttpClient client, string path)
    {
        using var page = await client.GetAsync(path);
        var match = TokenPattern().Match(await page.Content.ReadAsStringAsync());
        Assert.True(match.Success, $"No antiforgery token found on {path}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string path,
        Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = await ReadTokenAsync(client, path);
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    private static async Task<string> RegisterAsync(AuthWebApplicationFactory factory)
    {
        var email = NewEmail();
        using var client = factory.NewClient();
        using var response = await PostAsync(client, "/account/register", new()
        {
            ["Email"] = email,
            ["Password"] = StrongPassword,
            ["ConfirmPassword"] = StrongPassword
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return email;
    }
}
