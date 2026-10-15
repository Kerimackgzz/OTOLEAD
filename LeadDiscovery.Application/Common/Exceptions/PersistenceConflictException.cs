namespace LeadDiscovery.Application.Common.Exceptions;

/// <summary>
/// Raised by the persistence layer when a unique/concurrency constraint rejects a write. It carries no
/// provider or SQL detail so services can translate it into a safe contract error.
/// </summary>
public sealed class PersistenceConflictException : Exception
{
    public PersistenceConflictException() : base("The write conflicted with a concurrent change.")
    {
    }
}
