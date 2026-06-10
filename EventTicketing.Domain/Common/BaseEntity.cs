using MediatR;

namespace EventTicketing.Domain.Common;

/// <summary>
/// Base class for all domain entities. Provides infrastructure for domain events
/// and optimistic concurrency control via a row version.
/// </summary>
public abstract class BaseEntity
{
    private readonly List<INotification> _domainEvents = new();

    /// <summary>
    /// The domain events raised by this entity. Read-only for external consumers.
    /// </summary>
    public IReadOnlyCollection<INotification> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>
    /// System row version for optimistic locking (maps to PostgreSQL xmin).
    /// </summary>
    public uint Version { get; private set; }

    /// <summary>
    /// Adds a domain event to the internal collection.
    /// </summary>
    /// <param name="domainEvent">The event to raise.</param>
    protected void AddDomainEvent(INotification domainEvent) => _domainEvents.Add(domainEvent);

    /// <summary>
    /// Clears all pending domain events. Called by the persistence layer after
    /// converting them to outbox messages.
    /// </summary>
    public void ClearDomainEvents() => _domainEvents.Clear();
}