using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace EventTicketing.Application.UnitTests.Handlers
{
    public class ConfirmBookingCommandHandlerTests : IDisposable
    {
        private readonly AppDbContext _context;
        private readonly ConfirmBookingCommandHandler _handler;

        public ConfirmBookingCommandHandlerTests()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
            _context = new AppDbContext(options);
            _handler = new ConfirmBookingCommandHandler(_context);
        }

        private void InitializeRowVersion(TicketType ticketType)
        {
            var property = typeof(TicketType).GetProperty("RowVersion");
            property?.SetValue(ticketType, new byte[8]);
        }

        [Fact(Skip = "Need integration tests with real DB due to RowVersion")]
        public async Task Handle_ValidBooking_ShouldConfirmAndGenerateTickets()
        {
            // Arrange
            var eventId = Guid.NewGuid();
            var ticketTypeId = Guid.NewGuid();
            var ticketType = new TicketType("Standard", 100, 10, eventId);
            InitializeRowVersion(ticketType);
            _context.TicketTypes.Add(ticketType);
            await _context.SaveChangesAsync();

            var booking = new Booking(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(10));
            booking.AddItem(ticketType.Id, 2);
            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            var command = new ConfirmBookingCommand(booking.Id, booking.UserId);

            // Act
            var result = await _handler.Handle(command, CancellationToken.None);

            // Assert
            var updatedBooking = await _context.Bookings
                .Include(b => b.Items)
                    .ThenInclude(i => i.TicketType)
                .Include(b => b.Tickets)
                .FirstOrDefaultAsync(b => b.Id == booking.Id);
            Assert.Equal(BookingStatus.Confirmed, updatedBooking.Status);
            Assert.Equal(2, updatedBooking.Tickets.Count);
            Assert.All(updatedBooking.Tickets, t => Assert.Equal(ticketType.Id, t.TicketTypeId));
            Assert.Equal(booking.Id, updatedBooking.Tickets.First().BookingId);
        }

        [Fact(Skip = "Need integration tests with real DB due to RowVersion")]
        public async Task Handle_BookingNotFound_ShouldThrowException()
        {
            // Arrange
            var command = new ConfirmBookingCommand(Guid.NewGuid(), Guid.NewGuid());

            // Act & Assert
            await Assert.ThrowsAsync<Exception>(() => _handler.Handle(command, CancellationToken.None));
        }

        public void Dispose()
        {
            _context.Database.EnsureDeleted();
            _context.Dispose();
        }
    }
}