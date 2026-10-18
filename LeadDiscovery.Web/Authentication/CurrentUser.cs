using System.Security.Claims;
using LeadDiscovery.Application.Abstractions.Authentication;

namespace LeadDiscovery.Web.Authentication;

public sealed class CurrentUser(
    IHttpContextAccessor httpContextAccessor,
    BackgroundUserContext backgroundUser) : ICurrentUser
{
    public Guid UserId
    {
        get
        {
            if (backgroundUser.UserId is { } jobOwner)
                return jobOwner;

            var value = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out var userId)
                ? userId
                : throw new InvalidOperationException("The authenticated user identifier is missing or invalid.");
        }
    }
}
