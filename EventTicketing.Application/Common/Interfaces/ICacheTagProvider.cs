namespace EventTicketing.Application.Common.Interfaces
{
    public interface ICacheTagProvider<in TRequest>
    {
        string? GetTag(TRequest request);
    }

}