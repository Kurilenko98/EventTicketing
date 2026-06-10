namespace EventTicketing.Domain.Common;

/// <summary>
/// Value object carrying the input data for creating or updating a ticket type.
/// </summary>
public record TicketTypeInfo(Guid? Id, string Name, decimal Price, int Quantity);