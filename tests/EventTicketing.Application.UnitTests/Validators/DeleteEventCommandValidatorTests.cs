using EventTicketing.Application.Features.Events.Commands;
using EventTicketing.Application.Features.Events.Validation;
using FluentAssertions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EventTicketing.Application.UnitTests.Validators
{
    public class DeleteEventCommandValidatorTests
    {
        private readonly DeleteEventCommandValidator _validator = new();

        [Fact]
        public void Should_BeValid_WithCorrectData()
        {
            var command = new DeleteEventCommand(Guid.NewGuid(), Guid.NewGuid().ToString());
            var result = _validator.Validate(command);
            result.IsValid.Should().BeTrue();
        }

        [Fact]
        public void Should_HaveError_WhenIdEmpty()
        {
            var command = new DeleteEventCommand(Guid.Empty, Guid.NewGuid().ToString());
            var result = _validator.Validate(command);
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.PropertyName == "Id");
        }

        [Fact]
        public void Should_HaveError_WhenIdempotencyKeyEmpty()
        {
            var command = new DeleteEventCommand(Guid.NewGuid(), "");
            var result = _validator.Validate(command);
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.PropertyName == "IdempotencyKey");
        }
    }
}
