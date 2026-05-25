using Microsoft.Extensions.Options;

namespace EventTicketing.Application.UnitTests.Helpers;

public class TestOptionsSnapshot<T> : IOptionsSnapshot<T> where T : class
{
    private readonly T _value;
    public TestOptionsSnapshot(T value) => _value = value;
    public T Value => _value;
    public T Get(string? name) => _value;
}