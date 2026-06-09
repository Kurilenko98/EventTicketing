namespace EventTicketing.Domain.Exceptions;

public class EntityNotFoundException : DomainException
{
    public string EntityName { get; } = null!;
    public object? EntityId { get; } = null!;

    public EntityNotFoundException(string entityName, object? entityId)
        : base($"{entityName} with ID '{entityId}' was not found.")
    {
        EntityName = entityName;
        EntityId = entityId;
    }
}