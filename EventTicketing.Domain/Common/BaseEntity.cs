using MediatR;

namespace EventTicketing.Domain.Common;

public abstract class BaseEntity
{
    private readonly List<INotification> _domainEvents = new();
    public IReadOnlyCollection<INotification> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>
    /// System row version for optimistic locking (PostgreSQL xmin).
    /// </summary>
    public uint Version { get; private set; }

    protected void AddDomainEvent(INotification domainEvent) => _domainEvents.Add(domainEvent);
    public void ClearDomainEvents() => _domainEvents.Clear();
}