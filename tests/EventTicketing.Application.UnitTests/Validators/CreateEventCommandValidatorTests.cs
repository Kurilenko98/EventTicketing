using EventTicketing.Application.Features.Events.Commands;
using FluentAssertions;
using Xunit;

namespace EventTicketing.Application.UnitTests.Validators;

public class CreateEventCommandValidatorTests
{
    private readonly CreateEventCommandValidator _validator = new();

    [Fact]
    public void Should_BeValid_WithCorrectData()
    {
        var command = new CreateEventCommand(
            Guid.NewGuid(),
            "Valid Title",
            "Description",
            DateTime.UtcNow.AddDays(1),
            DateTime.UtcNow.AddDays(2),
            "Location",
            new List<TicketTypeInput> { new TicketTypeInput("Type", 100, 10) });

        var result = _validator.Validate(command);
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    public void Should_HaveError_WhenTitleInvalid(string title)
    {
        var command = new CreateEventCommand(
            Guid.NewGuid(),
            title,
            "Desc",
            DateTime.UtcNow.AddDays(1),
            DateTime.UtcNow.AddDays(2),
            "Loc",
            new List<TicketTypeInput> { new TicketTypeInput("Type", 100, 10) });

        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Title");
    }

    [Fact]
    public void Should_HaveError_WhenEndDateNotGreaterThanStartDate()
    {
        // Arrange
        var now = DateTime.UtcNow;
        var command = new CreateEventCommand(
            Guid.NewGuid(),
            "Title",
            "Desc",
            now.AddDays(2),           // Start через 2 дня
            now.AddDays(1),           // End раньше Start — нарушение
            "Loc",
            new List<TicketTypeInput> { new TicketTypeInput("Type", 100, 10) });

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "EndDate",
            because: "EndDate must be greater than StartDate");
    }

    [Fact]
    public void Should_BeValid_WhenStartDateInPast()
    {
        // Проверяем, что валидатор не ругается на прошедшую дату начала
        var command = new CreateEventCommand(
            Guid.NewGuid(),
            "Title",
            "Desc",
            DateTime.UtcNow.AddDays(-5),
            DateTime.UtcNow.AddDays(2),
            "Loc",
            new List<TicketTypeInput> { new TicketTypeInput("Type", 100, 10) });

        var result = _validator.Validate(command);
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Should_HaveError_WhenNoTicketTypes()
    {
        var command = new CreateEventCommand(
            Guid.NewGuid(),
            "Title",
            "Desc",
            DateTime.UtcNow.AddDays(1),
            DateTime.UtcNow.AddDays(2),
            "Loc",
            new List<TicketTypeInput>());

        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "TicketTypes");
    }
}