using EventTicketing.Application.Features.Bookings.Commands;
using FluentAssertions;
using Xunit;

namespace EventTicketing.Application.UnitTests.Validators;

public class CancelBookingCommandValidatorTests
{
    private readonly CancelBookingCommandValidator _validator = new();

    [Fact]
    public void Should_BeValid_WithCorrectIds()
    {
        var command = new CancelBookingCommand(Guid.NewGuid(), Guid.NewGuid());
        var result = _validator.Validate(command);
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Should_HaveError_WithEmptyIds()
    {
        var command = new CancelBookingCommand(Guid.Empty, Guid.Empty);
        var result = _validator.Validate(command);
        result.IsValid.Should().BeFalse();
    }
}

// ConfirmBookingCommandValidatorTests аналогично