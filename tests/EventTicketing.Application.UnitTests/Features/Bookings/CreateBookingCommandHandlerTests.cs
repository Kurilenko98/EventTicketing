using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Application.UnitTests.Helpers;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using Moq;
using Xunit;

namespace EventTicketing.Application.UnitTests.Features.Bookings;

public class CreateBookingCommandHandlerTests
{
    private readonly Mock<IApplicationDbContext> _contextMock;
    private readonly Mock<TimeProvider> _timeProviderMock;
    private readonly CreateBookingCommandHandler _handler;
    private readonly DateTimeOffset _fixedNow;

    public CreateBookingCommandHandlerTests()
    {
        _contextMock = new Mock<IApplicationDbContext>();
        _timeProviderMock = new Mock<TimeProvider>();

        _fixedNow = new DateTimeOffset(2026, 5, 20, 14, 0, 0, TimeSpan.Zero);
        _timeProviderMock.Setup(tp => tp.GetUtcNow()).Returns(_fixedNow);

        _handler = new CreateBookingCommandHandler(_contextMock.Object, _timeProviderMock.Object);
    }

    [Fact]
    public async Task Handle_ShouldThrowEntityNotFoundException_WhenTicketTypeDoesNotExist()
    {
        var eventId = Guid.NewGuid();
        var command = new CreateBookingCommand(Guid.NewGuid(), eventId, Guid.NewGuid(), 1, Guid.NewGuid().ToString());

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
    public async Task Handle_ShouldThrowBusinessRuleViolationException_WhenTicketTypeBelongsToAnotherEvent()
    {
        var targetEventId = Guid.NewGuid();
        var foreignEventId = Guid.NewGuid();
        var ticketTypeId = Guid.NewGuid();

        var command = new CreateBookingCommand(Guid.NewGuid(), targetEventId, ticketTypeId, 1, Guid.NewGuid().ToString());

        var targetEvent = TestEntityFactory.CreateWithId<Event>(targetEventId,
            "Target Event", "Desc", _fixedNow.AddDays(1), _fixedNow.AddDays(2),
            "Location", Guid.NewGuid(), _fixedNow);

        var ticketType = TestEntityFactory.CreateWithId<TicketType>(ticketTypeId,
            "VIP", 100.0m, 50, foreignEventId);

        _contextMock.SetupAsyncQueryable(ctx => ctx.Set<Event>(), new[] { targetEvent });
        _contextMock.SetupAsyncQueryable(ctx => ctx.Set<TicketType>(), new[] { ticketType });

        var ex = await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            _handler.Handle(command, CancellationToken.None));

        Assert.Equal("Ticket type does not belong to the specified event.", ex.Message);
    }
}