using System;

namespace EventTicketing.Application.Common.Idempotency;

/// <summary>
/// Выбрасывается, когда запрос с указанным ключом уже выполняется в данный момент.
/// </summary>
public class IdempotencyConflictException : Exception
{
    public string Key { get; }

    public IdempotencyConflictException(string key)
        : base($"Request with idempotency key '{key}' is already in progress.")
    {
        Key = key;
    }
}