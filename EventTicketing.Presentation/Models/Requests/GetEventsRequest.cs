namespace EventTicketing.Presentation.Models.Requests;

/// <summary>
/// HTTP request model for querying events with optional filters and pagination.
/// </summary>
public record GetEventsRequest(
    int PageNumber = 1,
    int PageSize = 10,
    string? SearchTerm = null,
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    string? Location = null
);