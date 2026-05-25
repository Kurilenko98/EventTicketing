namespace EventTicketing.Presentation.Models.Requests;

/// <summary>
/// Request body for updating an existing event.
/// </summary>
public record UpdateEventRequest(
    string Title,
    string Description,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    string Location,
    List<TicketTypeRequestInput> TicketTypes);

/// <summary>
/// Ticket type definition within an update event request.
/// </summary>
public record TicketTypeRequestInput(
    Guid? Id,
    string Name,
    decimal Price,
    int Quantity);