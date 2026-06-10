namespace EventTicketing.Application.Common.Interfaces
{
    /// <summary>
    /// Provides a cache tag for the given request so that related cache entries
    /// can be grouped and invalidated together.
    /// </summary>
    /// <typeparam name="TRequest">The type of the request.</typeparam>
    public interface ICacheTagProvider<in TRequest>
    {
        /// <summary>
        /// Returns the tag associated with the request, or <c>null</c> if no
        /// grouping is required.
        /// </summary>
        string? GetTag(TRequest request);
    }
}