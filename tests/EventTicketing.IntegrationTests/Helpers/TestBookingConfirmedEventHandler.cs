using EventTicketing.Domain.Events;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EventTicketing.IntegrationTests.Helpers;

public class TestBookingConfirmedEventHandler : INotificationHandler<BookingConfirmedEvent>
{
    private readonly ILogger<TestBookingConfirmedEventHandler> _logger;

    public TestBookingConfirmedEventHandler(ILogger<TestBookingConfirmedEventHandler> logger)
    {
        _logger = logger;
    }

    public Task Handle(BookingConfirmedEvent notification, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Test handler for BookingConfirmedEvent {BookingId}", notification.BookingId);
        return Task.CompletedTask;
    }
}