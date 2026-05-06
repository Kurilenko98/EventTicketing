using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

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

    public EntityNotFoundException(string message) : base(message) { }
}