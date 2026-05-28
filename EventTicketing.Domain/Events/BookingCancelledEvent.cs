using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

public record BookingCancelledEvent(
    Guid BookingId,
    IReadOnlyList<BookingItemInfo> Items,
    Guid MessageId = default) : INotification, IHasMessageId;