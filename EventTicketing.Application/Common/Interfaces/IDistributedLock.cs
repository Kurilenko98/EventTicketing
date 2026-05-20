namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Distributed locking to prevent race conditions when updating the cache.
/// </summary>
public interface IDistributedLock
{
    /// <summary>
    /// Attempts to acquire a lock. Returns a token on success, null if the resource is busy.
    /// </summary>
    /// <param name="key">The lock key.</param>
    /// <param name="duration">The lock lifetime.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The lock token, or null if acquisition failed.</returns>
    Task<string?> AcquireAsync(string key, TimeSpan duration, CancellationToken ct);

    /// <summary>
    /// Releases the lock using the token obtained during acquisition.
    /// </summary>
    /// <param name="key">Lock key.</param>
    /// <param name="lockToken">Token obtained from <see cref="AcquireAsync"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    Task ReleaseAsync(string key, string lockToken, CancellationToken ct);
}