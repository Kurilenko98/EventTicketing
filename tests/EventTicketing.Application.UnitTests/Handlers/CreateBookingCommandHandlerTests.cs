using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace EventTicketing.Application.UnitTests.Handlers
{
    public class CreateBookingCommandHandlerTests : IDisposable
    {
        private readonly AppDbContext _context;
        private readonly CreateBookingCommandHandler _handler;

        public CreateBookingCommandHandlerTests()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
            _context = new AppDbContext(options);
            _handler = new CreateBookingCommandHandler(_context);
        }

        private void InitializeRowVersion(TicketType ticketType)
        {
            var property = typeof(TicketType).GetProperty("RowVersion");
            property?.SetValue(ticketType, new byte[8]);
        }

        [Fact]
        public async Task Handle_ValidCommand_ShouldCreateBookingAndDecreaseRemaining()
        {
            // Arrange
            var organizerId = Guid.NewGuid();
            var ev = new Event("Test Event", "Description", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", organizerId);
            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            var ticketType = new TicketType("Standard", 100, 10, ev.Id);
            InitializeRowVersion(ticketType);
            _context.TicketTypes.Add(ticketType);
            await _context.SaveChangesAsync();

            var command = new CreateBookingCommand(Guid.NewGuid(), ev.Id, ticketType.Id, 3);

            // Act
            var result = await _handler.Handle(command, CancellationToken.None);

            // Assert
            var updatedTicketType = await _context.TicketTypes.FindAsync(ticketType.Id);
            Assert.Equal(7, updatedTicketType.Remaining);

            var booking = await _context.Bookings
                .Include(b => b.Items)
                .FirstOrDefaultAsync(b => b.Id == result.BookingId);
            Assert.NotNull(booking);
            Assert.Equal(3, booking.Items.Sum(i => i.Quantity));
            Assert.Equal(DateTime.UtcNow.AddMinutes(10), booking.ExpiresAt, TimeSpan.FromSeconds(1));
        }

        [Fact]
        public async Task Handle_InsufficientTickets_ShouldThrowException()
        {
            // Arrange
            var organizerId = Guid.NewGuid();
            var ev = new Event("Test Event", "Description", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", organizerId);
            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            var ticketType = new TicketType("Standard", 100, 2, ev.Id);
            InitializeRowVersion(ticketType);
            _context.TicketTypes.Add(ticketType);
            await _context.SaveChangesAsync();

            var command = new CreateBookingCommand(Guid.NewGuid(), ev.Id, ticketType.Id, 3);

            // Act & Assert
            await Assert.ThrowsAsync<BusinessRuleViolationException>(() => _handler.Handle(command, CancellationToken.None));
        }

        [Fact]
        public async Task Handle_TicketTypeNotFound_ShouldThrowException()
        {
            // Arrange
            var eventId = Guid.NewGuid();
            var ticketTypeId = Guid.NewGuid();

            var command = new CreateBookingCommand(Guid.NewGuid(), eventId, ticketTypeId, 3);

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