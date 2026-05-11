namespace EventTicketing.Application.Common.Behaviors;

/// <summary>
/// Маркерный интерфейс для команд, требующих проверки принадлежности пользователю.
/// </summary>
public interface IUserRequest
{
    Guid UserId { get; }
}