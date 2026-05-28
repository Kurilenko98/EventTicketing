using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

public record BookingConfirmedEvent(
    Guid BookingId,
    Guid UserId,
    List<Guid> TicketIds,
    Guid MessageId = default) : INotification, IHasMessageId;