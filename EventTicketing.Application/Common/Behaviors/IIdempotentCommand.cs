using MediatR;

namespace EventTicketing.Application.Common.Behaviors;

// Базовый не-генерический интерфейс для команд, возвращающих Unit
public interface IIdempotentCommand : IRequest, IIdempotentCommand<Unit> { }

// Генерический интерфейс для команд с возвращаемым значением
public interface IIdempotentCommand<out TResponse> : IRequest<TResponse> { }