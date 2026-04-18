using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Exceptions;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace EventTicketing.Application.UnitTests.Handlers
{
    public class CancelBookingCommandHandlerTests : IDisposable
    {
        private readonly AppDbContext _context;
        private readonly CancelBookingCommandHandler _handler;

        public CancelBookingCommandHandlerTests()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
            _context = new AppDbContext(options);
            _handler = new CancelBookingCommandHandler(_context);
        }

        private void InitializeRowVersion(TicketType ticketType)
        {
            var property = typeof(TicketType).GetProperty("RowVersion");
            property?.SetValue(ticketType, new byte[8]);
        }

        [Fact]
        public async Task Handle_ValidBooking_ShouldCancelAndReleaseSeats()
        {
            // Arrange
            var userId = Guid.NewGuid();
            var eventId = Guid.NewGuid();
            var ticketTypeId = Guid.NewGuid();
            var ticketType = new TicketType("Standard", 100, 10, eventId);
            InitializeRowVersion(ticketType);
            _context.TicketTypes.Add(ticketType);
            await _context.SaveChangesAsync();

            ticketType.TryReserve(2);
            await _context.SaveChangesAsync();

            var booking = new Booking(userId, DateTime.UtcNow.AddMinutes(10));
            booking.AddItem(ticketType.Id, 2);
            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            var command = new CancelBookingCommand(booking.Id, userId);

            // Act
            await _handler.Handle(command, CancellationToken.None);

            // Assert
            var updatedBooking = await _context.Bookings
                .Include(b => b.Items)
                .FirstOrDefaultAsync(b => b.Id == booking.Id);
            Assert.Equal(BookingStatus.Cancelled, updatedBooking.Status);

            var updatedTicketType = await _context.TicketTypes.FindAsync(ticketType.Id);
            Assert.Equal(10, updatedTicketType.Remaining);
        }

        [Fact]
        public async Task Handle_WrongUser_ShouldThrowUnauthorizedDomainException()
        {
            // Arrange
            var ownerId = Guid.NewGuid();
            var otherUserId = Guid.NewGuid();
            var eventId = Guid.NewGuid();
            var ticketTypeId = Guid.NewGuid();
            var ticketType = new TicketType("Standard", 100, 10, eventId);
            InitializeRowVersion(ticketType);
            _context.TicketTypes.Add(ticketType);
            await _context.SaveChangesAsync();

            ticketType.TryReserve(2);
            await _context.SaveChangesAsync();

            var booking = new Booking(ownerId, DateTime.UtcNow.AddMinutes(10));
            booking.AddItem(ticketType.Id, 2);
            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            var command = new CancelBookingCommand(booking.Id, otherUserId);

            // Act & Assert
            await Assert.ThrowsAsync<UnauthorizedDomainException>(() => _handler.Handle(command, CancellationToken.None));
        }

        [Fact]
        public async Task Handle_BookingNotFound_ShouldThrowException()
        {
            // Arrange
            var command = new CancelBookingCommand(Guid.NewGuid(), Guid.NewGuid());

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