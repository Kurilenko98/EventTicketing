// File: \tests\EventTicketing.Application.UnitTests\Validators\CreateEventCommandValidatorTests.cs
using EventTicketing.Application.Features.Events.Commands;
using EventTicketing.Application.Features.Events.Validation;
using FluentAssertions;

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
            DateTimeOffset.UtcNow.AddDays(1),
            DateTimeOffset.UtcNow.AddDays(2),
            "Location",
            new List<TicketTypeInput> { new TicketTypeInput("Type", 100, 10) },
            Guid.NewGuid().ToString());

        var result = _validator.Validate(command);
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Should_HaveError_WhenIdempotencyKeyIsInvalid(string? invalidKey)
    {
        var command = new CreateEventCommand(
            Guid.NewGuid(),
            "Valid Title",
            "Description",
            DateTimeOffset.UtcNow.AddDays(1),
            DateTimeOffset.UtcNow.AddDays(2),
            "Location",
            new List<TicketTypeInput> { new TicketTypeInput("Type", 100, 10) },
            invalidKey!);

        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "IdempotencyKey");
    }

    [Theory]
    [InlineData("")]
    public void Should_HaveError_WhenTitleInvalid(string title)
    {
        var command = new CreateEventCommand(
            Guid.NewGuid(),
            title,
            "Desc",
            DateTimeOffset.UtcNow.AddDays(1),
            DateTimeOffset.UtcNow.AddDays(2),
            "Loc",
            new List<TicketTypeInput> { new TicketTypeInput("Type", 100, 10) },
            Guid.NewGuid().ToString());

        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Title");
    }

    [Fact]
    public void Should_HaveError_WhenEndDateNotGreaterThanStartDate()
    {
        var now = DateTimeOffset.UtcNow;
        var command = new CreateEventCommand(
            Guid.NewGuid(),
            "Title",
            "Desc",
            now.AddDays(2),
            now.AddDays(1),
            "Loc",
            new List<TicketTypeInput> { new TicketTypeInput("Type", 100, 10) },
            Guid.NewGuid().ToString());

        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "EndDate");
    }

    [Fact]
    public void Should_BeValid_WhenStartDateInPast()
    {
        var command = new CreateEventCommand(
            Guid.NewGuid(),
            "Title",
            "Desc",
            DateTimeOffset.UtcNow.AddDays(-5),
            DateTimeOffset.UtcNow.AddDays(2),
            "Loc",
            new List<TicketTypeInput> { new TicketTypeInput("Type", 100, 10) },
            Guid.NewGuid().ToString());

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
            DateTimeOffset.UtcNow.AddDays(1),
            DateTimeOffset.UtcNow.AddDays(2),
            "Loc",
            new List<TicketTypeInput>(),
            Guid.NewGuid().ToString());

        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "TicketTypes");
    }
}