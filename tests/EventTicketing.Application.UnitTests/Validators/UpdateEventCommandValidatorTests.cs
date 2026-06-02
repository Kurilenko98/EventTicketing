using EventTicketing.Application.Features.Events.Commands;
using FluentAssertions;

namespace EventTicketing.Application.UnitTests.Validators;

public class UpdateEventCommandValidatorTests
{
    private readonly UpdateEventCommandValidator _validator = new();

    [Fact]
    public void Should_BeValid_WithCorrectData()
    {
        var command = new UpdateEventCommand(
    Guid.NewGuid(),
    "Title",
    "Desc",
    DateTime.UtcNow.AddDays(1),
    DateTime.UtcNow.AddDays(2),
    "Loc",
    new List<TicketTypeCommandInput> { new TicketTypeCommandInput(Guid.NewGuid(), "Type", 100, 10) },
    Guid.NewGuid().ToString());

        var result = _validator.Validate(command);
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Should_HaveError_WhenNoTicketTypes()
    {
        var command = new UpdateEventCommand(
            Guid.NewGuid(),
            "Title",
            "Desc",
            DateTime.UtcNow.AddDays(1),
            DateTime.UtcNow.AddDays(2),
            "Loc",
            new List<TicketTypeCommandInput>(),
            Guid.NewGuid().ToString());

        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "TicketTypes");
    }
}