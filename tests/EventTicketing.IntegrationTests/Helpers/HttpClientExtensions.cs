// tests/EventTicketing.IntegrationTests/Helpers/HttpClientExtensions.cs
using System.Net.Http.Json;

namespace EventTicketing.IntegrationTests.Helpers;

public static class HttpClientExtensions
{
    public static async Task<HttpResponseMessage> PostWithIdempotencyAsync(
        this HttpClient client, string url, HttpContent content,
        string? userId = null, string? roles = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (userId != null) request.Headers.Add("X-User-Id", userId);
        if (roles != null) request.Headers.Add("X-Roles", roles);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> PutWithIdempotencyAsync(
        this HttpClient client, string url, HttpContent content,
        string? userId = null, string? roles = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, url) { Content = content };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (userId != null) request.Headers.Add("X-User-Id", userId);
        if (roles != null) request.Headers.Add("X-Roles", roles);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> DeleteWithIdempotencyAsync(
        this HttpClient client, string url,
        string? userId = null, string? roles = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, url);
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (userId != null) request.Headers.Add("X-User-Id", userId);
        if (roles != null) request.Headers.Add("X-Roles", roles);
        return await client.SendAsync(request);
    }
}