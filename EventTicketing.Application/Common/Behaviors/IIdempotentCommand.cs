namespace EventTicketing.Application.Common.Behaviors;

/// <summary>Общий маркер для команд, требующих идемпотентной обработки.</summary>
public interface IIdempotentMarker { }

/// <summary>Маркер для идемпотентной команды без возвращаемого значения (Unit).</summary>
public interface IIdempotentCommand : IIdempotentMarker { }

/// <summary>Маркер для идемпотентной команды с возвращаемым значением.</summary>
public interface IIdempotentCommand<out TResponse> : IIdempotentMarker { }