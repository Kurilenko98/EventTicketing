namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Distributed locking to prevent race conditions when updating the cache.
/// </summary>
public interface IDistributedLock
{
    /// <summary>
    /// Attempts to acquire a lock. Returns a token on success, null if the resource is busy.
    /// Operation is responsive to cancellation.
    /// </summary>
    Task<string?> AcquireAsync(string key, TimeSpan duration, CancellationToken ct);

    /// <summary>
    /// Releases the lock using the token obtained during acquisition.
    /// This method explicitly ignores cancellation to guarantee infrastructure cleanup.
    /// </summary>
    Task ReleaseAsync(string key, string lockToken);
}