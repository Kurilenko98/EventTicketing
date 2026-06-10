namespace EventTicketing.Application.Common.Exceptions;

/// <summary>
/// Thrown when a requested resource is not found or the caller lacks access.
/// </summary>
public class ResourceNotFoundException : Exception
{
    /// <summary>
    /// The logical name of the resource type (e.g., "Event").
    /// </summary>
    public string ResourceName { get; }

    /// <summary>
    /// The identifier of the requested resource.
    /// </summary>
    public object? ResourceId { get; }

    /// <summary>
    /// Initializes a new instance with the resource name and identifier.
    /// </summary>
    /// <param name="resourceName">The logical resource name.</param>
    /// <param name="resourceId">The resource identifier.</param>
    public ResourceNotFoundException(string resourceName, object? resourceId)
        : base($"{resourceName} with ID '{resourceId}' is not accessible or does not exist.")
    {
        ResourceName = resourceName;
        ResourceId = resourceId;
    }
}