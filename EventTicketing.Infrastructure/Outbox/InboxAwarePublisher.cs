using EventTicketing.Domain.Outbox;
using EventTicketing.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicketing.Infrastructure.Outbox;

public class InboxAwarePublisher
{
    private readonly AppDbContext _context;
    private readonly IServiceProvider _serviceProvider;
    private readonly TimeProvider _timeProvider;

    public InboxAwarePublisher(AppDbContext context, IServiceProvider serviceProvider, TimeProvider timeProvider)
    {
        _context = context;
        _serviceProvider = serviceProvider;
        _timeProvider = timeProvider;
    }

    public async Task PublishAsync(Guid messageId, object domainEvent, CancellationToken ct)
    {
        var eventType = domainEvent.GetType();
        var handlerType = typeof(INotificationHandler<>).MakeGenericType(eventType);
        var handlers = _serviceProvider.GetServices(handlerType).ToList();

        if (handlers.Count == 0) return;

        // Один запрос для всех уже обработанных обработчиков
        var handledTypes = await _context.InboxMessages
            .Where(m => m.MessageId == messageId)
            .Select(m => m.HandlerType)
            .ToListAsync(ct);

        var handledSet = new HashSet<string>(handledTypes);

        foreach (var handler in handlers)
        {
            var handlerName = handler!.GetType().FullName!;
            if (handledSet.Contains(handlerName)) continue;

            // DLR вместо рефлексии
            await ((dynamic)handler).Handle((dynamic)domainEvent, ct);

            _context.InboxMessages.Add(new InboxMessage(messageId, handlerName, _timeProvider.GetUtcNow()));
        }
    }
}