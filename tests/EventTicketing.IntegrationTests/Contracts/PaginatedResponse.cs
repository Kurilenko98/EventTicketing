namespace EventTicketing.IntegrationTests.Contracts;

/// <summary>
/// Client-side DTO for deserializing paginated API responses.
/// Keeps tests decoupled from server internal models.
/// </summary>
public record PaginatedResponse<T>(
    List<T> Items,
    int PageNumber,
    int TotalPages,
    int TotalCount,
    bool HasPreviousPage,
    bool HasNextPage
);