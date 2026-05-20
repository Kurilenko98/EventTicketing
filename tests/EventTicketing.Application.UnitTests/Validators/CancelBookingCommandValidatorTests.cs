using EventTicketing.Application.Features.Bookings.Commands;
using FluentAssertions;
using FluentValidation;
using Xunit;

namespace EventTicketing.Application.UnitTests.Validators;

public class CancelBookingCommandValidatorTests
{
    private readonly CancelBookingCommandValidator _validator = new();

    [Fact]
    public void Should_BeValid_WithCorrectIds()
    {
        var command = new CancelBookingCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid().ToString());
        var result = _validator.Validate(command);
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Should_HaveError_WithEmptyIds()
    {
        var command = new CancelBookingCommand(Guid.Empty, Guid.Empty, Guid.NewGuid().ToString());
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Should_HaveError_WhenIdempotencyKeyEmpty()
    {
        // Передаём пустую строку
        var command = new CancelBookingCommand(Guid.NewGuid(), Guid.NewGuid(), "");
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "IdempotencyKey");
    }

    [Fact]
    public void Should_HaveError_WhenIdempotencyKeyNotGuid()
    {
        var command = new CancelBookingCommand(Guid.NewGuid(), Guid.NewGuid(), "not-a-guid");
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "IdempotencyKey");
    }

    [Fact]
    public void Should_HaveError_WhenIdempotencyKeyTooLong()
    {
        var longKey = new string('x', 256);
        var command = new CancelBookingCommand(Guid.NewGuid(), Guid.NewGuid(), longKey);
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "IdempotencyKey");
    }
}