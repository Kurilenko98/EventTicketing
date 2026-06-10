using EventTicketing.Application.Features.Events.Commands;

namespace EventTicketing.Presentation.Models.Requests;

/// <summary>
/// Request body for creating a new event with its ticket types.
/// </summary>
public record CreateEventRequest(
    string Title,
    string Description,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    string Location,
    List<TicketTypeInput> TicketTypes);