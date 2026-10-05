using LeadDiscovery.Web.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace LeadDiscovery.Tests.Web;

public sealed class ApiAwareCookieRedirectsTests
{
    [Theory]
    [InlineData("/api/v1/products", StatusCodes.Status401Unauthorized, true)]
    [InlineData("/products", StatusCodes.Status302Found, false)]
    public async Task LoginRedirectDistinguishesApiFromMvc(
        string path,
        int expectedStatusCode,
        bool expectNoLocation)
    {
        var options = CreateOptions();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = path;
        var context = CreateRedirectContext(httpContext, options, "https://localhost/account/login");

        await options.Events.OnRedirectToLogin(context);

        Assert.Equal(expectedStatusCode, httpContext.Response.StatusCode);
        Assert.Equal(expectNoLocation, !httpContext.Response.Headers.ContainsKey("Location"));
    }

    [Fact]
    public async Task AccessDeniedRedirectReturns403ForApi()
    {
        var options = CreateOptions();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/api/v1/campaigns";
        var context = CreateRedirectContext(httpContext, options, "https://localhost/account/access-denied");

        await options.Events.OnRedirectToAccessDenied(context);

        Assert.Equal(StatusCodes.Status403Forbidden, httpContext.Response.StatusCode);
        Assert.False(httpContext.Response.Headers.ContainsKey("Location"));
    }

    private static CookieAuthenticationOptions CreateOptions()
    {
        var options = new CookieAuthenticationOptions();
        ApiAwareCookieRedirects.Configure(options);
        return options;
    }

    private static RedirectContext<CookieAuthenticationOptions> CreateRedirectContext(
        HttpContext httpContext,
        CookieAuthenticationOptions options,
        string redirectUri) =>
        new(
            httpContext,
            new AuthenticationScheme(
                CookieAuthenticationDefaults.AuthenticationScheme,
                CookieAuthenticationDefaults.AuthenticationScheme,
                typeof(CookieAuthenticationHandler)),
            options,
            new AuthenticationProperties(),
            redirectUri);
}
