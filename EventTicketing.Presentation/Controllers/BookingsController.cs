using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Application.Features.Bookings.Queries;
using EventTicketing.Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace EventTicketing.Presentation.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class BookingsController : ControllerBase
    {
        private readonly IMediator _mediator;

        public BookingsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        private Guid GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdClaim))
                throw new UnauthorizedAccessException("User not authenticated");
            return Guid.Parse(userIdClaim);
        }

        [HttpPost]
        public async Task<ActionResult<CreateBookingResult>> CreateBooking([FromBody] CreateBookingRequest request)
        {
            var userId = GetCurrentUserId();
            var command = new CreateBookingCommand(userId, request.EventId, request.TicketTypeId, request.Quantity);
            var result = await _mediator.Send(command);
            return CreatedAtAction(nameof(GetBookingById), new { id = result.BookingId }, result);
        }

        [HttpPost("{id}/confirm")]
        public async Task<ActionResult<ConfirmBookingResult>> ConfirmBooking(Guid id)
        {
            var userId = GetCurrentUserId();
            var result = await _mediator.Send(new ConfirmBookingCommand(id, userId));
            return Ok(result);
        }

        [HttpPost("{id}/cancel")]
        public async Task<IActionResult> CancelBooking(Guid id)
        {
            var userId = GetCurrentUserId();
            await _mediator.Send(new CancelBookingCommand(id, userId));
            return NoContent();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<BookingDto>> GetBookingById(Guid id)
        {
            var booking = await _mediator.Send(new GetBookingByIdQuery(id));
            return Ok(booking);
        }
        [HttpGet]
        public async Task<ActionResult<List<BookingSummaryDto>>> GetMyBookings()
        {
            var userId = GetCurrentUserId();
            var bookings = await _mediator.Send(new GetUserBookingsQuery(userId));
            return Ok(bookings);
        }

        [HttpGet("user/{userId}")]
        public async Task<ActionResult<List<BookingSummaryDto>>> GetUserBookings(Guid userId)
        {
            var currentUserId = GetCurrentUserId();
            var isAdminOrOrganizer = User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Organizer);

            if (currentUserId != userId && !isAdminOrOrganizer)
                return Forbid();

            var bookings = await _mediator.Send(new GetUserBookingsQuery(userId));
            return Ok(bookings);
        }

    }

    public record CreateBookingRequest(Guid EventId, Guid TicketTypeId, int Quantity);
}