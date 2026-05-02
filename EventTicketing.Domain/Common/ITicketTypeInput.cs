namespace EventTicketing.Domain.Common;

public interface ITicketTypeInput
{
    Guid? Id { get; }
    string Name { get; }
    decimal Price { get; }
    int Quantity { get; }
}