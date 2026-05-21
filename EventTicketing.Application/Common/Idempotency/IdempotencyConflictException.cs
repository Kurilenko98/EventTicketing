using System;

namespace EventTicketing.Application.Common.Idempotency;

/// <summary>
/// Thrown when a request with the specified key is already in progress.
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