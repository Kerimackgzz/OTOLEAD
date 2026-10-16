namespace LeadDiscovery.Web.Authentication;

/// <summary>
/// Lets a background worker run Application services on behalf of one job owner. It is scoped, and only the
/// worker's own DI scope ever sets it: request scopes never do, so an HTTP caller cannot act as another user.
/// </summary>
public sealed class BackgroundUserContext
{
    public Guid? UserId { get; private set; }

    public void RunAs(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("A background user id is required.", nameof(userId));

        UserId = userId;
    }
}
