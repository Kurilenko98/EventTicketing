using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public class CreateBookingCommandHandler : IRequestHandler<CreateBookingCommand, CreateBookingResult>
    {
        private readonly IApplicationDbContext _context;

        public CreateBookingCommandHandler(IApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<CreateBookingResult> Handle(CreateBookingCommand request, CancellationToken cancellationToken)
        {
            // Загружаем тип билета
            var ticketType = await _context.Set<TicketType>()
                .FirstOrDefaultAsync(tt => tt.Id == request.TicketTypeId && tt.EventId == request.EventId, cancellationToken);

            if (ticketType == null)
                throw new Exception("Ticket type not found");

            // Пытаемся зарезервировать места
            if (!ticketType.TryReserve(request.Quantity))
                throw new Exception("Not enough tickets available");

            // Создаём бронь
            var expiresAt = DateTime.UtcNow.AddMinutes(10);
            var booking = new Booking(request.UserId, expiresAt);
            booking.AddItem(request.TicketTypeId, request.Quantity);

            _context.Set<Booking>().Add(booking);

            // Сохраняем изменения (одна транзакция)
            await _context.SaveChangesAsync(cancellationToken);

            return new CreateBookingResult(booking.Id, expiresAt);
        }
    }
}