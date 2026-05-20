using EventTicketing.Application.Features.Bookings.Commands;
using FluentAssertions;
using Xunit;

namespace EventTicketing.Application.UnitTests.Validators;

public class ConfirmBookingCommandValidatorTests
{
    private readonly ConfirmBookingCommandValidator _validator = new();

    [Fact]
    public void Should_BeValid_WithCorrectData()
    {
        var command = new ConfirmBookingCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid().ToString());
        var result = _validator.Validate(command);
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Should_HaveError_WhenBookingIdEmpty()
    {
        var command = new ConfirmBookingCommand(Guid.Empty, Guid.NewGuid(), Guid.NewGuid().ToString());
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "BookingId");
    }

    [Fact]
    public void Should_HaveError_WhenUserIdEmpty()
    {
        var command = new ConfirmBookingCommand(Guid.NewGuid(), Guid.Empty, Guid.NewGuid().ToString());
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "UserId");
    }

    [Fact]
    public void Should_HaveError_WhenIdempotencyKeyEmpty()
    {
        var command = new ConfirmBookingCommand(Guid.NewGuid(), Guid.NewGuid(), "");
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "IdempotencyKey");
    }

    [Fact]
    public void Should_HaveError_WhenIdempotencyKeyNotGuid()
    {
        var command = new ConfirmBookingCommand(Guid.NewGuid(), Guid.NewGuid(), "not-a-guid");
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "IdempotencyKey");
    }

    [Fact]
    public void Should_HaveError_WhenIdempotencyKeyTooLong()
    {
        var longKey = new string('x', 256);
        var command = new ConfirmBookingCommand(Guid.NewGuid(), Guid.NewGuid(), longKey);
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "IdempotencyKey");
    }
}