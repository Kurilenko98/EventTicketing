using MediatR;
using Microsoft.Extensions.Logging;

namespace EventTicketing.IntegrationTests.Helpers;

public class NullDomainEventHandler<TEvent> : INotificationHandler<TEvent> where TEvent : INotification
{
    private readonly ILogger<NullDomainEventHandler<TEvent>> _logger;

    public NullDomainEventHandler(ILogger<NullDomainEventHandler<TEvent>> logger)
    {
        _logger = logger;
    }

    public Task Handle(TEvent notification, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Handling event {EventType} in test", typeof(TEvent).Name);
        return Task.CompletedTask;
    }
}