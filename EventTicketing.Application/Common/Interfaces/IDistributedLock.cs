namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Abstraction for a distributed lock mechanism used to prevent cache stampedes
/// and coordinate concurrent operations.
/// </summary>
public interface IDistributedLock
{
    /// <summary>
    /// Attempts to acquire a lock identified by <paramref name="key"/> for the
    /// specified <paramref name="duration"/>. Returns a non-null lock token on
    /// success, or <c>null</c> if the resource is already locked.
    /// </summary>
    /// <param name="key">The unique lock identifier.</param>
    /// <param name="duration">How long the lock will be held.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A lock token used for release, or <c>null</c>.</returns>
    Task<string?> AcquireAsync(string key, TimeSpan duration, CancellationToken ct);

    /// <summary>
    /// Releases the lock represented by <paramref name="lockToken"/>.
    /// Ignores cancellation to guarantee infrastructure cleanup.
    /// </summary>
    Task ReleaseAsync(string key, string lockToken);
}