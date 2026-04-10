using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

public record DeleteEventCommand(Guid Id) : IRequest;