using System.Threading;
using System.Threading.Tasks;

namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Распределённая блокировка для предотвращения гонок при обновлении кэша.
/// </summary>
public interface IDistributedLock
{
    /// <summary>Пытается захватить блокировку на указанное время.</summary>
    Task<bool> AcquireAsync(string key, TimeSpan duration, CancellationToken cancellationToken);

    /// <summary>Освобождает блокировку.</summary>
    Task ReleaseAsync(string key, CancellationToken cancellationToken);
}