namespace LeadDiscovery.Application.Common.Exceptions;

public sealed class ServiceUnavailableException(string detail) : Exception(detail);
