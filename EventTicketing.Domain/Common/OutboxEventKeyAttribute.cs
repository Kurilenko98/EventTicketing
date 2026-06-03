namespace EventTicketing.Domain.Common;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class OutboxEventKeyAttribute : Attribute
{
    public string Key { get; }
    public OutboxEventKeyAttribute(string key) => Key = key;
}