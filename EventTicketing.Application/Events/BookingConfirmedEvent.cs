using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EventTicketing.Application.Events;

public record BookingConfirmedEvent(Guid BookingId, Guid UserId, List<Guid> TicketIds);