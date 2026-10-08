namespace LeadDiscovery.Application.Common.Exceptions;

public sealed class ResourceNotFoundException : Exception
{
    public ResourceNotFoundException() : base("The requested resource was not found.")
    {
    }
}
