namespace EventTicketing.Domain.Exceptions;

/// <summary>
/// Thrown when an entity could not be found by its identifier.
/// </summary>
public class EntityNotFoundException : DomainException
{
    /// <summary>
    /// The logical name of the entity type.
    /// </summary>
    public string EntityName { get; } = null!;

    /// <summary>
    /// The identifier that was used to search for the entity.
    /// </summary>
    public object? EntityId { get; } = null!;

    /// <summary>
    /// Initializes a new instance with the entity name and identifier.
    /// </summary>
    public EntityNotFoundException(string entityName, object? entityId)
        : base($"{entityName} with ID '{entityId}' was not found.")
    {
        EntityName = entityName;
        EntityId = entityId;
    }
}