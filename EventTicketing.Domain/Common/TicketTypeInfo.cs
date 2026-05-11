// Domain/Common/TicketTypeInfo.cs
namespace EventTicketing.Domain.Common;

public record TicketTypeInfo(Guid? Id, string Name, decimal Price, int Quantity);