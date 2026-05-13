namespace EventTicketing.Application.Common.Interfaces;

public interface IApplicationUser
{
    Guid Id { get; }
    string? Email { get; }
}