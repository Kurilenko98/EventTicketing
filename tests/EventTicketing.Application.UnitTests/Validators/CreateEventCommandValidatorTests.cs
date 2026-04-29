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
    public void Should_HaveError_WhenDatesInvalid()
    {
        var command = new CreateEventCommand(
            Guid.NewGuid(),
            "Title",
            "Desc",
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow.AddDays(1),
            "Loc",
            new List<TicketTypeInput> { new TicketTypeInput("Type", 100, 10) });

        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "StartDate");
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