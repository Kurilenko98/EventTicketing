using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Options;
using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Application.UnitTests.Helpers;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using Moq;

namespace EventTicketing.Application.UnitTests.Features.Bookings;

public class CreateBookingCommandHandlerTests
{
    private readonly Mock<IApplicationDbContext> _contextMock;
    private readonly Mock<TimeProvider> _timeProviderMock;
    private readonly Mock<ICurrentUserService> _currentUserServiceMock;
    private readonly CreateBookingCommandHandler _handler;
    private readonly DateTimeOffset _fixedNow;

    public CreateBookingCommandHandlerTests()
    {
        _contextMock = new Mock<IApplicationDbContext>();
        _timeProviderMock = new Mock<TimeProvider>();
        _currentUserServiceMock = new Mock<ICurrentUserService>();

        _fixedNow = new DateTimeOffset(2026, 5, 20, 14, 0, 0, TimeSpan.Zero);
        _timeProviderMock.Setup(tp => tp.GetUtcNow()).Returns(_fixedNow);
        _currentUserServiceMock.Setup(c => c.GetRequiredUserId()).Returns(Guid.NewGuid());

        var bookingOptions = new TestOptionsSnapshot<BookingOptions>(
            new BookingOptions { ReservationDuration = TimeSpan.FromMinutes(10) });

        _handler = new CreateBookingCommandHandler(
            _contextMock.Object,
            _timeProviderMock.Object,
            bookingOptions,
            _currentUserServiceMock.Object);
    }

    // Тесты теперь создают команды без UserId
    [Fact]
    public async Task Handle_ShouldThrowEntityNotFoundException_WhenTicketTypeDoesNotExist()
    {
        var eventId = Guid.NewGuid();
        var command = new CreateBookingCommand(eventId, Guid.NewGuid(), 1, Guid.NewGuid().ToString());

        var ev = TestEntityFactory.CreateWithId<Event>(eventId,
            "Test Event", "Desc", _fixedNow.AddDays(1), _fixedNow.AddDays(2),
            "Location", Guid.NewGuid(), _fixedNow);

        _contextMock.SetupAsyncQueryable(ctx => ctx.Set<Event>(), new[] { ev });
        _contextMock.SetupAsyncQueryable(ctx => ctx.Set<TicketType>(), Array.Empty<TicketType>());

        var ex = await Assert.ThrowsAsync<EntityNotFoundException>(() =>
            _handler.Handle(command, CancellationToken.None));
        Assert.Equal(nameof(TicketType), ex.EntityName);
    }

    [Fact]
    public async Task Handle_WhenTicketTypeDoesNotBelongToEvent_ThrowsEntityNotFoundException()
    {
        var targetEventId = Guid.NewGuid();
        var foreignTicketTypeId = Guid.NewGuid();
        var command = new CreateBookingCommand(targetEventId, foreignTicketTypeId, 1, Guid.NewGuid().ToString());

        var ev = TestEntityFactory.CreateWithId<Event>(targetEventId,
            "Test", "Desc", _fixedNow.AddDays(1), _fixedNow.AddDays(2), "Location", Guid.NewGuid(), _fixedNow);
        ev.TicketTypes.Clear();

        _contextMock.SetupAsyncQueryable(ctx => ctx.Set<Event>(), new[] { ev });

        var ex = await Assert.ThrowsAsync<EntityNotFoundException>(() =>
            _handler.Handle(command, CancellationToken.None));
        Assert.Equal(nameof(TicketType), ex.EntityName);
    }
}