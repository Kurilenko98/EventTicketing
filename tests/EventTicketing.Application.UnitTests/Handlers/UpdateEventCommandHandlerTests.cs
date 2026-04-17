using EventTicketing.Application.Common.Constants;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Features.Events.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace EventTicketing.Application.UnitTests.Handlers
{
    public class UpdateEventCommandHandlerTests : IDisposable
    {
        private readonly AppDbContext _context;
        private readonly Mock<ICacheService> _cacheServiceMock;
        private readonly Mock<ICurrentUserService> _currentUserServiceMock;
        private readonly UpdateEventCommandHandler _handler;

        public UpdateEventCommandHandlerTests()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
            _context = new AppDbContext(options);
            _cacheServiceMock = new Mock<ICacheService>();
            _currentUserServiceMock = new Mock<ICurrentUserService>();
            _handler = new UpdateEventCommandHandler(_context, _cacheServiceMock.Object, _currentUserServiceMock.Object);
        }

        private void InitializeRowVersion(TicketType ticketType)
        {
            var property = typeof(TicketType).GetProperty("RowVersion");
            property?.SetValue(ticketType, new byte[8]);
        }

        [Fact]
        public async Task Handle_ValidUpdate_NoBookings_ShouldSucceed()
        {
            // Arrange
            var organizerId = Guid.NewGuid();
            var ev = new Event("Old Title", "Old Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Old Location", organizerId);
            var oldTicketType = new TicketType("Old Type", 50, 10, ev.Id);
            ev.TicketTypes.Add(oldTicketType);
            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            _currentUserServiceMock.Setup(x => x.UserId).Returns(organizerId);
            _currentUserServiceMock.Setup(x => x.IsInRole("Admin")).Returns(false);
            _currentUserServiceMock.Setup(x => x.IsAuthenticated).Returns(true);

            var command = new UpdateEventCommand(
                ev.Id,
                "New Title",
                "New Desc",
                DateTime.UtcNow.AddDays(2),
                DateTime.UtcNow.AddDays(3),
                "New Location",
                new List<TicketTypeUpdateInput>
                {
                    new TicketTypeUpdateInput(null, "New Type", 75, 15)
                });

            // Act
            await _handler.Handle(command, CancellationToken.None);

            // Assert
            var updatedEvent = await _context.Events.Include(e => e.TicketTypes).FirstOrDefaultAsync(e => e.Id == ev.Id);
            Assert.Equal("New Title", updatedEvent.Title);
            Assert.Equal("New Desc", updatedEvent.Description);
            Assert.Equal("New Location", updatedEvent.Location);
            Assert.Single(updatedEvent.TicketTypes);
            Assert.Equal("New Type", updatedEvent.TicketTypes.First().Name);
            Assert.Equal(75, updatedEvent.TicketTypes.First().Price);
            Assert.Equal(15, updatedEvent.TicketTypes.First().Quantity);

            _cacheServiceMock.Verify(x => x.RemoveAsync($"{CacheConstants.EventDetailKeyPrefix}:{ev.Id}", It.IsAny<CancellationToken>()), Times.Once);
            _cacheServiceMock.Verify(x => x.RemoveByPatternAsync($"{CacheConstants.EventsListKeyPrefix}:*", It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Handle_WithExistingBookings_ShouldThrowBusinessRuleViolationException()
        {
            // Arrange
            var organizerId = Guid.NewGuid();
            var ev = new Event("Event", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", organizerId);
            var ticketType = new TicketType("Standard", 100, 10, ev.Id);
            ev.TicketTypes.Add(ticketType);
            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            // Создаем бронирование (BookingItem)
            var booking = new Booking(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(10));
            booking.AddItem(ticketType.Id, 2);
            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            _currentUserServiceMock.Setup(x => x.UserId).Returns(organizerId);
            _currentUserServiceMock.Setup(x => x.IsInRole("Admin")).Returns(false);
            _currentUserServiceMock.Setup(x => x.IsAuthenticated).Returns(true);

            var command = new UpdateEventCommand(
                ev.Id,
                "New Title",
                "Desc",
                DateTime.UtcNow.AddDays(2),
                DateTime.UtcNow.AddDays(3),
                "Location",
                new List<TicketTypeUpdateInput> { new TicketTypeUpdateInput(null, "New Type", 100, 10) });

            // Act & Assert
            var exception = await Assert.ThrowsAsync<BusinessRuleViolationException>(() => _handler.Handle(command, CancellationToken.None));
            Assert.Equal("Cannot modify ticket types for an event that already has bookings.", exception.Message);
        }

        [Fact]
        public async Task Handle_NotOrganizerAndNotAdmin_ShouldThrowUnauthorizedDomainException()
        {
            // Arrange
            var organizerId = Guid.NewGuid();
            var otherUserId = Guid.NewGuid();
            var ev = new Event("Event", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", organizerId);
            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            _currentUserServiceMock.Setup(x => x.UserId).Returns(otherUserId);
            _currentUserServiceMock.Setup(x => x.IsInRole("Admin")).Returns(false);
            _currentUserServiceMock.Setup(x => x.IsAuthenticated).Returns(true);

            var command = new UpdateEventCommand(
                ev.Id,
                "New Title",
                "Desc",
                DateTime.UtcNow.AddDays(2),
                DateTime.UtcNow.AddDays(3),
                "Location",
                new List<TicketTypeUpdateInput> { new TicketTypeUpdateInput(null, "Type", 100, 10) });

            // Act & Assert
            await Assert.ThrowsAsync<UnauthorizedDomainException>(() => _handler.Handle(command, CancellationToken.None));
        }

        [Fact]
        public async Task Handle_AdminCanUpdateAnyEvent_ShouldSucceed()
        {
            // Arrange
            var organizerId = Guid.NewGuid();
            var adminId = Guid.NewGuid();
            var ev = new Event("Event", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", organizerId);
            var oldTicketType = new TicketType("Old Type", 50, 10, ev.Id);
            ev.TicketTypes.Add(oldTicketType);
            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            _currentUserServiceMock.Setup(x => x.UserId).Returns(adminId);
            _currentUserServiceMock.Setup(x => x.IsInRole("Admin")).Returns(true);
            _currentUserServiceMock.Setup(x => x.IsAuthenticated).Returns(true);

            var command = new UpdateEventCommand(
                ev.Id,
                "Admin Updated",
                "Desc",
                DateTime.UtcNow.AddDays(2),
                DateTime.UtcNow.AddDays(3),
                "Location",
                new List<TicketTypeUpdateInput> { new TicketTypeUpdateInput(null, "Admin Type", 200, 20) });

            // Act
            await _handler.Handle(command, CancellationToken.None);

            // Assert
            var updatedEvent = await _context.Events.Include(e => e.TicketTypes).FirstOrDefaultAsync(e => e.Id == ev.Id);
            Assert.Equal("Admin Updated", updatedEvent.Title);
        }

        [Fact]
        public async Task Handle_EventNotFound_ShouldThrowEntityNotFoundException()
        {
            // Arrange
            _currentUserServiceMock.Setup(x => x.UserId).Returns(Guid.NewGuid());
            _currentUserServiceMock.Setup(x => x.IsAuthenticated).Returns(true);

            var command = new UpdateEventCommand(
                Guid.NewGuid(),
                "Title",
                "Desc",
                DateTime.UtcNow,
                DateTime.UtcNow.AddDays(1),
                "Loc",
                new List<TicketTypeUpdateInput>());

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