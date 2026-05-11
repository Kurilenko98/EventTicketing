using System.Threading;
using System.Threading.Tasks;

namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Сервис для обработки просроченных броней.
/// </summary>
public interface IBookingExpiryService
{
    /// <summary>Выполняет массовое истечение броней и возврат билетов.</summary>
    Task ProcessExpiredBookingsAsync(CancellationToken cancellationToken);
}