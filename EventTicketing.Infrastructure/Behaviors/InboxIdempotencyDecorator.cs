using EventTicketing.Domain.Common;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Persistence.Outbox;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.Behaviors;

public sealed class InboxIdempotencyDecorator<TNotification> : INotificationHandler<TNotification>
    where TNotification : INotification
{
    private readonly INotificationHandler<TNotification> _inner;
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<InboxIdempotencyDecorator<TNotification>> _logger;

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

    public async Task Handle(TNotification notification, CancellationToken ct)
    {
        if (notification is not IHasMessageId withId || withId.MessageId == Guid.Empty)
        {
            // Прямой вызов или тестовые события без MessageId — пропускаем проверку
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

        // Регистрация в Change Tracker. Фактическая фиксация произойдёт атомарно
        // в OutboxProcessorJob.ProcessSingleMessageWithIsolationAsync вместе с
        // изменением статуса OutboxMessage в рамках одной транзакции.
        _db.Set<InboxMessage>().Add(new InboxMessage(withId.MessageId, handlerType, _timeProvider.GetUtcNow()));
    }
}