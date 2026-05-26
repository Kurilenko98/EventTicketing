using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Application.Common.Options;
using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Application.UnitTests.Helpers;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using Microsoft.Extensions.Options;
using Moq;

namespace EventTicketing.Application.UnitTests.Features.Bookings;

public class CreateBookingCommandHandlerTests
{
    private readonly Mock<IEventRepository> _eventRepoMock = new();
    private readonly Mock<IBookingRepository> _bookingRepoMock = new();
    private readonly Mock<IUnitOfWork> _uowMock = new();
    private readonly Mock<ICurrentUserService> _currentUserServiceMock = new();
    private readonly Mock<TimeProvider> _timeProviderMock = new();
    private readonly IOptionsSnapshot<BookingOptions> _bookingOptions;
    private readonly CreateBookingCommandHandler _handler;
    private readonly DateTimeOffset _fixedNow;

    public CreateBookingCommandHandlerTests()
    {
        _fixedNow = new DateTimeOffset(2026, 5, 20, 14, 0, 0, TimeSpan.Zero);
        _timeProviderMock.Setup(tp => tp.GetUtcNow()).Returns(_fixedNow);
        _currentUserServiceMock.Setup(c => c.GetRequiredUserId()).Returns(Guid.NewGuid());

        _bookingOptions = new TestOptionsSnapshot<BookingOptions>(
            new BookingOptions { ReservationDuration = TimeSpan.FromMinutes(10) });

        _handler = new CreateBookingCommandHandler(
            _eventRepoMock.Object,
            _bookingRepoMock.Object,
            _uowMock.Object,
            _timeProviderMock.Object,
            _bookingOptions,
            _currentUserServiceMock.Object);
    }

    [Fact]
    public async Task Handle_WhenEventNotFound_ThrowsEntityNotFoundException()
    {
        var command = new CreateBookingCommand(Guid.NewGuid(), Guid.NewGuid(), 1, Guid.NewGuid().ToString());
        _eventRepoMock.Setup(r => r.GetByIdWithTicketTypesAsync(command.EventId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Event?)null);

        var ex = await Assert.ThrowsAsync<EntityNotFoundException>(() => _handler.Handle(command, CancellationToken.None));
        Assert.Equal(nameof(Event), ex.EntityName);
    }

    [Fact]
    public async Task Handle_WhenEventAlreadyStarted_ThrowsBusinessRuleViolationException()
    {
        var eventId = Guid.NewGuid();
        var command = new CreateBookingCommand(eventId, Guid.NewGuid(), 1, Guid.NewGuid().ToString());
        // Событие уже началось: StartDate <= текущего момента
        var ev = TestEntityFactory.CreateWithId<Event>(eventId,
            "Past Event", "Desc", _fixedNow.AddDays(-1), _fixedNow.AddDays(2),
            "Loc", Guid.NewGuid(), _fixedNow);
        _eventRepoMock.Setup(r => r.GetByIdWithTicketTypesAsync(eventId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ev);

        await Assert.ThrowsAsync<BusinessRuleViolationException>(() => _handler.Handle(command, CancellationToken.None));
    }

    [Fact]
    public async Task Handle_WhenTicketTypeNotFound_ThrowsEntityNotFoundException()
    {
        var eventId = Guid.NewGuid();
        var command = new CreateBookingCommand(eventId, Guid.NewGuid(), 1, Guid.NewGuid().ToString());
        var ev = TestEntityFactory.CreateWithId<Event>(eventId,
            "Test", "Desc", _fixedNow.AddDays(1), _fixedNow.AddDays(2),
            "Loc", Guid.NewGuid(), _fixedNow);
        ev.TicketTypes.Clear();
        _eventRepoMock.Setup(r => r.GetByIdWithTicketTypesAsync(eventId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ev);

        var ex = await Assert.ThrowsAsync<EntityNotFoundException>(() => _handler.Handle(command, CancellationToken.None));
        Assert.Equal(nameof(TicketType), ex.EntityName);
    }

    [Fact]
    public async Task Handle_WhenNotEnoughTickets_ThrowsBusinessRuleViolationException()
    {
        var eventId = Guid.NewGuid();
        var ticketTypeId = Guid.NewGuid();
        var command = new CreateBookingCommand(eventId, ticketTypeId, 2, Guid.NewGuid().ToString());
        var ticketType = TestEntityFactory.CreateWithId<TicketType>(ticketTypeId,
            "VIP", 100m, 1, eventId); // всего 1 билет
        var ev = TestEntityFactory.CreateWithId<Event>(eventId,
            "Test", "Desc", _fixedNow.AddDays(1), _fixedNow.AddDays(2),
            "Loc", Guid.NewGuid(), _fixedNow);
        ev.TicketTypes.Add(ticketType);
        _eventRepoMock.Setup(r => r.GetByIdWithTicketTypesAsync(eventId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ev);

        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            _handler.Handle(command, CancellationToken.None));
    }

    [Fact]
    public async Task Handle_ValidRequest_ShouldCreateBookingAndSave()
    {
        var userId = Guid.NewGuid();
        _currentUserServiceMock.Setup(c => c.GetRequiredUserId()).Returns(userId);
        var eventId = Guid.NewGuid();
        var ticketTypeId = Guid.NewGuid();
        var command = new CreateBookingCommand(eventId, ticketTypeId, 2, Guid.NewGuid().ToString());
        var ticketType = TestEntityFactory.CreateWithId<TicketType>(ticketTypeId,
            "VIP", 100m, 10, eventId);
        var ev = TestEntityFactory.CreateWithId<Event>(eventId,
            "Test", "Desc", _fixedNow.AddDays(1), _fixedNow.AddDays(2),
            "Loc", Guid.NewGuid(), _fixedNow);
        ev.TicketTypes.Add(ticketType);
        _eventRepoMock.Setup(r => r.GetByIdWithTicketTypesAsync(eventId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ev);

        var result = await _handler.Handle(command, CancellationToken.None);

        Assert.NotNull(result);
        Assert.NotEqual(Guid.Empty, result.BookingId);
        Assert.Equal(_fixedNow.AddMinutes(10), result.ExpiresAt);
        _bookingRepoMock.Verify(r => r.Add(It.Is<Booking>(b => b.UserId == userId && b.Items.Sum(i => i.Quantity) == 2)), Times.Once);
        _uowMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}