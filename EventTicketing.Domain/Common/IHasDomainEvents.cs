namespace EventTicketing.Domain.Common;

public interface IHasDomainEvents
{
    IReadOnlyCollection<object> DomainEvents { get; }
    void ClearDomainEvents();
}