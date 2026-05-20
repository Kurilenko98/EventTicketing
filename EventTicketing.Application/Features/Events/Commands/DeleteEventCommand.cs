using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

//public record DeleteEventCommand(Guid Id) : IRequest<Unit>, IIdempotentCommand, ITransactionalCommand;
public record DeleteEventCommand(
    Guid Id,
    string IdempotencyKey
) : IRequest<Unit>, IIdempotentCommand, ITransactionalCommand;

