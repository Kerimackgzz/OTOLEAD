namespace LeadDiscovery.Application.Abstractions.Authentication;

public interface ICurrentUser
{
    Guid UserId { get; }
}
