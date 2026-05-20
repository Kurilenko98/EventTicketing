using EventTicketing.Application.Features.Bookings.Commands;
using FluentAssertions;
using Xunit;

namespace EventTicketing.Application.UnitTests.Validators;

public class CreateBookingCommandValidatorTests
{
    private readonly CreateBookingCommandValidator _validator = new();

    [Fact]
    public void Should_BeValid_WithCorrectData()
    {
        var validKey = Guid.NewGuid().ToString();
        var command = new CreateBookingCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, validKey);
        var result = _validator.Validate(command);
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void Should_HaveError_WhenQuantityInvalid(int quantity)
    {
        var validKey = Guid.NewGuid().ToString();
        var command = new CreateBookingCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), quantity, validKey);
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Quantity");
    }
    [Fact]
    public void Should_HaveError_WhenIdempotencyKeyEmpty()
    {
        var command = new CreateBookingCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, "");
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "IdempotencyKey");
    }

    [Fact]
    public void Should_HaveError_WhenIdempotencyKeyNotGuid()
    {
        var command = new CreateBookingCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, "not-a-guid");
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "IdempotencyKey");
    }

    [Fact]
    public void Should_HaveError_WhenIdempotencyKeyTooLong()
    {
        var longKey = new string('x', 256);
        var command = new CreateBookingCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, longKey);
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "IdempotencyKey");
    }
}