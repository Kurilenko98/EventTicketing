using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Exceptions;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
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

        [Fact]
        public async Task Handle_ValidBooking_ShouldConfirmAndGenerateTickets()
        {
            // Arrange
            var userId = Guid.NewGuid();
            var eventId = Guid.NewGuid();
            var organizerId = Guid.NewGuid();
            var ev = new Event("Test Event", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", organizerId);
            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            var ticketType = new TicketType("Standard", 100, 10, ev.Id);
            InitializeRowVersion(ticketType);
            _context.TicketTypes.Add(ticketType);
            await _context.SaveChangesAsync();

            ticketType.TryReserve(2);
            _context.Entry(ticketType).State = EntityState.Modified;
            await _context.SaveChangesAsync();

            var booking = new Booking(userId, DateTime.UtcNow.AddMinutes(10));
            booking.AddItem(ticketType.Id, 2);
            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            var command = new ConfirmBookingCommand(booking.Id, userId);

            // Act
            var result = await _handler.Handle(command, CancellationToken.None);

            // Assert
            var updatedBooking = await _context.Bookings
                .Include(b => b.Tickets)
                .FirstOrDefaultAsync(b => b.Id == booking.Id);
            Assert.Equal(BookingStatus.Confirmed, updatedBooking.Status);
            Assert.Equal(2, updatedBooking.Tickets.Count);
            Assert.Equal(2, result.TicketNumbers.Count);
            Assert.All(updatedBooking.Tickets, t => Assert.Equal(ticketType.Id, t.TicketTypeId));
            Assert.All(updatedBooking.Tickets, t => Assert.Equal(booking.Id, t.BookingId));

            // Outbox message should be created
            var outboxMessages = await _context.OutboxMessages.ToListAsync();
            Assert.Single(outboxMessages);
            Assert.Contains("BookingConfirmedEvent", outboxMessages[0].Type);
        }

        [Fact]
        public async Task Handle_ExpiredBooking_ShouldThrowInvalidOperationException()
        {
            // Arrange
            var userId = Guid.NewGuid();
            var eventId = Guid.NewGuid();
            var organizerId = Guid.NewGuid();
            var ev = new Event("Test Event", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", organizerId);
            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            var ticketType = new TicketType("Standard", 100, 10, ev.Id);
            InitializeRowVersion(ticketType);
            _context.TicketTypes.Add(ticketType);
            await _context.SaveChangesAsync();

            ticketType.TryReserve(2);
            _context.Entry(ticketType).State = EntityState.Modified;
            await _context.SaveChangesAsync();

            var booking = new Booking(userId, DateTime.UtcNow.AddMinutes(-10)); // expired
            booking.AddItem(ticketType.Id, 2);
            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            var command = new ConfirmBookingCommand(booking.Id, userId);

            // Act & Assert
            await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.Handle(command, CancellationToken.None));
        }

        [Fact]
        public async Task Handle_AlreadyConfirmedBooking_ShouldReturnExistingTicketNumbers()
        {
            // Arrange
            var userId = Guid.NewGuid();
            var eventId = Guid.NewGuid();
            var organizerId = Guid.NewGuid();
            var ev = new Event("Test Event", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", organizerId);
            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            var ticketType = new TicketType("Standard", 100, 10, ev.Id);
            InitializeRowVersion(ticketType);
            _context.TicketTypes.Add(ticketType);
            await _context.SaveChangesAsync();

            ticketType.TryReserve(2);
            _context.Entry(ticketType).State = EntityState.Modified;
            await _context.SaveChangesAsync();

            var booking = new Booking(userId, DateTime.UtcNow.AddMinutes(10));
            booking.AddItem(ticketType.Id, 2);
            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            // First confirmation
            var command = new ConfirmBookingCommand(booking.Id, userId);
            var firstResult = await _handler.Handle(command, CancellationToken.None);

            // Second confirmation attempt
            var secondResult = await _handler.Handle(command, CancellationToken.None);

            // Assert
            Assert.Equal(firstResult.TicketNumbers, secondResult.TicketNumbers);
            var bookingFromDb = await _context.Bookings.FindAsync(booking.Id);
            Assert.Equal(BookingStatus.Confirmed, bookingFromDb.Status);
        }

        [Fact]
        public async Task Handle_WrongUser_ShouldThrowUnauthorizedDomainException()
        {
            // Arrange
            var ownerId = Guid.NewGuid();
            var otherUserId = Guid.NewGuid();
            var eventId = Guid.NewGuid();
            var organizerId = Guid.NewGuid();
            var ev = new Event("Test Event", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", organizerId);
            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            var ticketType = new TicketType("Standard", 100, 10, ev.Id);
            InitializeRowVersion(ticketType);
            _context.TicketTypes.Add(ticketType);
            await _context.SaveChangesAsync();

            ticketType.TryReserve(2);
            _context.Entry(ticketType).State = EntityState.Modified;
            await _context.SaveChangesAsync();

            var booking = new Booking(ownerId, DateTime.UtcNow.AddMinutes(10));
            booking.AddItem(ticketType.Id, 2);
            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            var command = new ConfirmBookingCommand(booking.Id, otherUserId);

            // Act & Assert
            await Assert.ThrowsAsync<UnauthorizedDomainException>(() => _handler.Handle(command, CancellationToken.None));
        }

        [Fact]
        public async Task Handle_BookingNotFound_ShouldThrowEntityNotFoundException()
        {
            // Arrange
            var command = new ConfirmBookingCommand(Guid.NewGuid(), Guid.NewGuid());

            // Act & Assert
            await Assert.ThrowsAsync<EntityNotFoundException>(() => _handler.Handle(command, CancellationToken.None));
        }

        public void Dispose()
        {
            _context.Database.EnsureDeleted();
            _context.Dispose();
        }
    }
}