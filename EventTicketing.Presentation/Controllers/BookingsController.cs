using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Application.Features.Bookings.Queries;
using EventTicketing.Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicketing.Presentation.Controllers
{
    /// <summary>
    /// Booking lifecycle management. Requires authentication.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class BookingsController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly ICurrentUserService _currentUserService;

        /// <summary>Initializes a new instance of the <see cref="BookingsController"/> class.</summary>
        public BookingsController(IMediator mediator, ICurrentUserService currentUserService)
        {
            _mediator = mediator;
            _currentUserService = currentUserService;
        }

        /// <summary>
        /// Reserve tickets for an event. Creates a pending booking that expires after 10 minutes.
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<CreateBookingResult>> CreateBooking([FromBody] CreateBookingRequest request, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
        {
            var userId = _currentUserService.GetRequiredUserId();
            var command = new CreateBookingCommand(
                userId, request.EventId, request.TicketTypeId, request.Quantity,
                idempotencyKey ?? string.Empty);
            var result = await _mediator.Send(command);
            return CreatedAtAction(nameof(GetBookingById), new { id = result.BookingId }, result);
        }

        /// <summary>
        /// Confirm a pending booking. Generates tickets and marks the booking as completed.
        /// </summary>
        [HttpPost("{id}/confirm")]
        public async Task<ActionResult<ConfirmBookingResult>> ConfirmBooking(Guid id, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
        {
            var userId = _currentUserService.GetRequiredUserId();
            var result = await _mediator.Send(new ConfirmBookingCommand(id, userId, idempotencyKey ?? string.Empty));
            return Ok(result);
        }

        /// <summary>
        /// Cancel a booking. Releases reserved seats back to the event.
        /// </summary>
        [HttpPost("{id}/cancel")]
        public async Task<IActionResult> CancelBooking(Guid id, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
        {
            var userId = _currentUserService.GetRequiredUserId();
            await _mediator.Send(new CancelBookingCommand(id, userId, idempotencyKey ?? string.Empty));
            return NoContent();
        }

        /// <summary>
        /// Get booking details by ID.
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<BookingDto>> GetBookingById(Guid id)
        {
            var booking = await _mediator.Send(new GetBookingByIdQuery(id));
            return Ok(booking);
        }

        /// <summary>
        /// Get all bookings of the currently authenticated user.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<PaginatedList<BookingSummaryDto>>> GetMyBookings(
    [FromQuery] int pageNumber = 1,
    [FromQuery] int pageSize = 20)
        {
            var userId = _currentUserService.GetRequiredUserId();
            var result = await _mediator.Send(new GetUserBookingsQuery(userId, pageNumber, pageSize));
            return Ok(result);
        }

        /// <summary>
        /// Get bookings of a specific user (Admin only, or the user themselves).
        /// </summary>
        [HttpGet("user/{userId}")]
        public async Task<ActionResult<PaginatedList<BookingSummaryDto>>> GetUserBookings(
    Guid userId,
    [FromQuery] int pageNumber = 1,
    [FromQuery] int pageSize = 20)
        {
            // AuthorizationBehavior выполнит проверку прав автоматически
            var result = await _mediator.Send(new GetUserBookingsQuery(userId, pageNumber, pageSize));
            return Ok(result);
        }
    }

    /// <summary>
    /// Request body for creating a new booking.
    /// </summary>
    public record CreateBookingRequest(Guid EventId, Guid TicketTypeId, int Quantity);
}