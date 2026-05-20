namespace EventTicketing.Application.Common.Behaviors;

/// <summary>Базовый интерфейс для запросов, поддерживающих идемпотентность.</summary>
public interface IIdempotentRequest
{
    string IdempotencyKey { get; }
}

/// <summary>Маркер идемпотентной команды без возвращаемого значения.</summary>
public interface IIdempotentCommand : IIdempotentRequest { }

/// <summary>Маркер идемпотентной команды с возвращаемым значением.</summary>
public interface IIdempotentCommand<out TResponse> : IIdempotentRequest { }