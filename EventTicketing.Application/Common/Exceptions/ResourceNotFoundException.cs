namespace EventTicketing.Application.Common.Exceptions;

public class ResourceNotFoundException : Exception
{
    public string ResourceName { get; }
    public object? ResourceId { get; }

    public ResourceNotFoundException(string resourceName, object? resourceId)
        : base($"{resourceName} with ID '{resourceId}' is not accessible or does not exist.")
    {
        ResourceName = resourceName;
        ResourceId = resourceId;
    }
}