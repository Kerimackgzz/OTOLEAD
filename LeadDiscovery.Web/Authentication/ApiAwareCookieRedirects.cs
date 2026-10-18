using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace LeadDiscovery.Web.Authentication;

public static class ApiAwareCookieRedirects
{
    private static readonly PathString ApiPrefix = new("/api/v1");

    /// <summary>The page scripts mark their <c>fetch</c> calls with this header (lead detail panel).</summary>
    private const string FetchHeader = "X-Requested-With";

    public static void Configure(CookieAuthenticationOptions options)
    {
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LoginPath = "/account/login";
        options.AccessDeniedPath = "/account/access-denied";
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.Events.OnRedirectToLogin = context =>
            RedirectOrStatusCode(context, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context =>
            RedirectOrStatusCode(context, StatusCodes.Status403Forbidden);
    }

    private static Task RedirectOrStatusCode(
        RedirectContext<CookieAuthenticationOptions> context,
        int statusCode)
    {
        // API calls and the page scripts' fetch calls get a status code: a redirect would paint the login page
        // into a panel or hand an HTML body to a JSON client.
        if (context.Request.Path.StartsWithSegments(ApiPrefix)
            || context.Request.Headers.ContainsKey(FetchHeader))
        {
            context.Response.StatusCode = statusCode;
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    }
}
