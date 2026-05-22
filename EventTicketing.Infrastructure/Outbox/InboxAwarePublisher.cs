using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Persistence.Outbox;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;

namespace EventTicketing.Infrastructure.Outbox;

internal class InboxAwarePublisher
{
    private readonly AppDbContext _context;
    private readonly IServiceProvider _serviceProvider;
    private readonly TimeProvider _timeProvider;

    private static readonly ConcurrentDictionary<Type, Func<object, object, CancellationToken, Task>> _handlerCache = new();

    public InboxAwarePublisher(
        AppDbContext context,
        IServiceProvider serviceProvider,
        TimeProvider timeProvider)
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

        var invokeDelegate = GetOrCreateInvokeDelegate(eventType, handlerType);

        var alreadyHandled = await _context.InboxMessages
            .Where(m => m.MessageId == messageId)
            .Select(m => m.HandlerType)
            .ToListAsync(ct);
        var handledSet = new HashSet<string>(alreadyHandled);

        foreach (var handler in handlers)
        {
            if (handler == null) continue;

            var handlerName = handler.GetType().FullName!;
            if (handledSet.Contains(handlerName)) continue;

            await invokeDelegate(handler, domainEvent, ct);

            _context.InboxMessages.Add(new InboxMessage(messageId, handlerName, _timeProvider.GetUtcNow()));
        }
    }

    private static Func<object, object, CancellationToken, Task> GetOrCreateInvokeDelegate(
        Type eventType, Type handlerType)
    {
        return _handlerCache.GetOrAdd(eventType, _ =>
        {
            var method = handlerType.GetMethod("Handle", new[] { eventType, typeof(CancellationToken) })
                ?? throw new InvalidOperationException($"Method Handle not found on {handlerType}");

            var handlerParam = Expression.Parameter(typeof(object), "handler");
            var eventParam = Expression.Parameter(typeof(object), "evt");
            var tokenParam = Expression.Parameter(typeof(CancellationToken), "token");

            var castedHandler = Expression.Convert(handlerParam, handlerType);
            var castedEvent = Expression.Convert(eventParam, eventType);
            var methodCall = Expression.Call(castedHandler, method, castedEvent, tokenParam);

            var lambda = Expression.Lambda<Func<object, object, CancellationToken, Task>>(
                methodCall, handlerParam, eventParam, tokenParam);

            return lambda.Compile();
        });
    }
}