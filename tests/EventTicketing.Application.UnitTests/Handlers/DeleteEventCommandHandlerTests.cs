using EventTicketing.Application.Common.Constants;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Features.Events.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace EventTicketing.Application.UnitTests.Handlers
{
    public class DeleteEventCommandHandlerTests : IDisposable
    {
        private readonly AppDbContext _context;
        private readonly Mock<ICacheService> _cacheServiceMock;
        private readonly Mock<ICurrentUserService> _currentUserServiceMock;
        private readonly DeleteEventCommandHandler _handler;

        public DeleteEventCommandHandlerTests()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
            _context = new AppDbContext(options);
            _cacheServiceMock = new Mock<ICacheService>();
            _currentUserServiceMock = new Mock<ICurrentUserService>();
            _handler = new DeleteEventCommandHandler(_context, _cacheServiceMock.Object, _currentUserServiceMock.Object);
        }

        [Fact]
        public async Task Handle_ValidDelete_NoBookings_ShouldSucceed()
        {
            // Arrange
            var organizerId = Guid.NewGuid();
            var ev = new Event("Event", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", organizerId);
            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            _currentUserServiceMock.Setup(x => x.UserId).Returns(organizerId);
            _currentUserServiceMock.Setup(x => x.IsInRole("Admin")).Returns(false);
            _currentUserServiceMock.Setup(x => x.IsAuthenticated).Returns(true);

            var command = new DeleteEventCommand(ev.Id);

            // Act
            await _handler.Handle(command, CancellationToken.None);

            // Assert
            var deletedEvent = await _context.Events.FindAsync(ev.Id);
            Assert.Null(deletedEvent);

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

            var booking = new Booking(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(10));
            booking.AddItem(ticketType.Id, 2);
            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            _currentUserServiceMock.Setup(x => x.UserId).Returns(organizerId);
            _currentUserServiceMock.Setup(x => x.IsInRole("Admin")).Returns(false);
            _currentUserServiceMock.Setup(x => x.IsAuthenticated).Returns(true);

            var command = new DeleteEventCommand(ev.Id);

            // Act & Assert
            var exception = await Assert.ThrowsAsync<BusinessRuleViolationException>(() => _handler.Handle(command, CancellationToken.None));
            Assert.Equal("Cannot delete an event that already has bookings.", exception.Message);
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

            var command = new DeleteEventCommand(ev.Id);

            // Act & Assert
            await Assert.ThrowsAsync<UnauthorizedDomainException>(() => _handler.Handle(command, CancellationToken.None));
        }

        [Fact]
        public async Task Handle_AdminCanDeleteAnyEvent_ShouldSucceed()
        {
            // Arrange
            var organizerId = Guid.NewGuid();
            var adminId = Guid.NewGuid();
            var ev = new Event("Event", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", organizerId);
            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            _currentUserServiceMock.Setup(x => x.UserId).Returns(adminId);
            _currentUserServiceMock.Setup(x => x.IsInRole("Admin")).Returns(true);
            _currentUserServiceMock.Setup(x => x.IsAuthenticated).Returns(true);

            var command = new DeleteEventCommand(ev.Id);

            // Act
            await _handler.Handle(command, CancellationToken.None);

            // Assert
            Assert.Null(await _context.Events.FindAsync(ev.Id));
        }

        [Fact]
        public async Task Handle_EventNotFound_ShouldThrowEntityNotFoundException()
        {
            // Arrange
            _currentUserServiceMock.Setup(x => x.UserId).Returns(Guid.NewGuid());
            _currentUserServiceMock.Setup(x => x.IsAuthenticated).Returns(true);

            var command = new DeleteEventCommand(Guid.NewGuid());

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