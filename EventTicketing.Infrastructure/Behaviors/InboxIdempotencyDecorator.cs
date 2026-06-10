using EventTicketing.Domain.Common;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Persistence.Outbox;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.Behaviors;

/// <summary>
/// Decorator for <see cref="INotificationHandler{TNotification}"/> that ensures
/// each domain event (identified by <see cref="IHasMessageId.MessageId"/>) is
/// processed exactly once per handler type. Uses the <see cref="InboxMessage"/>
/// table for deduplication.
/// </summary>
/// <typeparam name="TNotification">The notification type.</typeparam>
public sealed class InboxIdempotencyDecorator<TNotification> : INotificationHandler<TNotification>
    where TNotification : INotification
{
    private readonly INotificationHandler<TNotification> _inner;
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<InboxIdempotencyDecorator<TNotification>> _logger;

    /// <summary>
    /// Initializes the decorator with the inner handler, database context, and time provider.
    /// </summary>
    public InboxIdempotencyDecorator(
        INotificationHandler<TNotification> inner,
        AppDbContext db,
        TimeProvider timeProvider,
        ILogger<InboxIdempotencyDecorator<TNotification>> logger)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task Handle(TNotification notification, CancellationToken ct)
    {
        if (notification is not IHasMessageId withId || withId.MessageId == Guid.Empty)
        {
            // Direct calls or test events without MessageId skip deduplication.
            await _inner.Handle(notification, ct);
            return;
        }

        string handlerType = _inner.GetType().FullName!;

        bool alreadyProcessed = await _db.Set<InboxMessage>()
            .AnyAsync(m => m.MessageId == withId.MessageId && m.HandlerType == handlerType, ct);

        if (alreadyProcessed)
        {
            _logger.LogWarning("Inbox duplicate detected and blocked. MessageId: {MessageId}, Handler: {HandlerType}",
                withId.MessageId, handlerType);
            return;
        }

        await _inner.Handle(notification, ct);

        // Registration is tracked by the change tracker and committed atomically
        // with the outbox message status update inside OutboxProcessorJob.
        _db.Set<InboxMessage>().Add(new InboxMessage(withId.MessageId, handlerType, _timeProvider.GetUtcNow()));
    }
}