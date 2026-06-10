namespace EventTicketing.Infrastructure.Caching;

/// <summary>
/// High-performance, thread-safe, keyed mutual-exclusion lock. Used as a local
/// fallback when the distributed lock is unavailable.
/// </summary>
/// <typeparam name="TKey">The key type, must not be null.</typeparam>
public sealed class KeyedLock<TKey> where TKey : notnull
{
    private readonly Dictionary<TKey, LockRef> _locks = [];
    private readonly object _syncRoot = new();

    /// <summary>
    /// Acquires a lock for the given key, waiting up to <paramref name="timeout"/>.
    /// Returns a disposable token that releases the lock on <see cref="IDisposable.Dispose"/>.
    /// </summary>
    public async Task<IDisposable> AcquireAsync(TKey key, TimeSpan timeout, CancellationToken ct)
    {
        LockRef lockRef;

        lock (_syncRoot)
        {
            if (!_locks.TryGetValue(key, out lockRef!))
            {
                lockRef = new LockRef(new SemaphoreSlim(1, 1));
                _locks[key] = lockRef;
            }
            lockRef.RefCount++;
        }

        bool entered = false;
        try
        {
            entered = await lockRef.Semaphore.WaitAsync(timeout, ct);
            if (!entered)
            {
                throw new TimeoutException($"Failed to acquire local cache lock for key '{key}' within {timeout}.");
            }

            return new ReleaseToken(key, this);
        }
        catch (Exception)
        {
            if (!entered)
            {
                ReleaseReference(key, lockRef, decrementOnly: true);
            }
            throw;
        }
    }

    private void Release(TKey key)
    {
        LockRef? lockRef;
        lock (_syncRoot)
        {
            if (!_locks.TryGetValue(key, out lockRef))
            {
                return;
            }
        }

        lockRef.Semaphore.Release();
        ReleaseReference(key, lockRef, decrementOnly: false);
    }

    private void ReleaseReference(TKey key, LockRef lockRef, bool decrementOnly)
    {
        lock (_syncRoot)
        {
            lockRef.RefCount--;
            if (lockRef.RefCount <= 0)
            {
                if (_locks.TryGetValue(key, out var current) && ReferenceEquals(current, lockRef))
                {
                    _locks.Remove(key);
                }

                if (decrementOnly)
                {
                    lockRef.Semaphore.Dispose();
                }
            }
        }
    }

    private sealed class ReleaseToken : IDisposable
    {
        private readonly TKey _key;
        private readonly KeyedLock<TKey> _owner;
        private int _disposed;

        public ReleaseToken(TKey key, KeyedLock<TKey> owner)
        {
            _key = key;
            _owner = owner;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _owner.Release(_key);
            }
        }
    }

    private sealed class LockRef
    {
        public readonly SemaphoreSlim Semaphore;
        public int RefCount;

        public LockRef(SemaphoreSlim semaphore)
        {
            Semaphore = semaphore;
            RefCount = 0;
        }
    }
}