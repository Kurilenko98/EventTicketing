using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

public record BookingConfirmedEvent(
    Guid BookingId,
    Guid UserId,
    IReadOnlyList<Guid> TicketIds,
    Guid MessageId = default) : INotification, IHasMessageId;