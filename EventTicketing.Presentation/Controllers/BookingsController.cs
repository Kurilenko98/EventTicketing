// EventTicketing.Presentation/Controllers/BookingsController.cs
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Application.Features.Bookings.Queries;
using EventTicketing.Presentation.Models.Requests;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicketing.Presentation.Controllers;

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

    /// <summary>
    /// Initializes a new instance of the <see cref="BookingsController"/> class.
    /// </summary>
    /// <param name="mediator">The MediatR instance.</param>
    /// <param name="currentUserService">Service for current user information.</param>
    public BookingsController(IMediator mediator, ICurrentUserService currentUserService)
    {
        _mediator = mediator;
        _currentUserService = currentUserService;
    }

    /// <summary>
    /// Reserves tickets for an event. Creates a pending booking that expires after 10 minutes.
    /// </summary>
    /// <param name="request">The booking request containing event, ticket type and quantity.</param>
    /// <param name="idempotencyKey">Idempotency key header (required).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>201 Created with the booking ID and expiration time.</returns>
    [HttpPost]
    public async Task<ActionResult<CreateBookingResult>> CreateBooking(
        [FromBody] CreateBookingRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return BadRequest(new { error = "The 'Idempotency-Key' header is required for this operation." });

        var command = new CreateBookingCommand(
            request.EventId, request.TicketTypeId, request.Quantity, idempotencyKey);
        var result = await _mediator.Send(command, ct);
        return CreatedAtAction(nameof(GetBookingById), new { id = result.BookingId }, result);
    }

    /// <summary>
    /// Confirms a pending booking. Generates tickets and marks the booking as completed.
    /// </summary>
    /// <param name="id">The booking ID.</param>
    /// <param name="idempotencyKey">Idempotency key header (required).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 OK with the generated ticket numbers.</returns>
    [HttpPost("{id}/confirm")]
    public async Task<ActionResult<ConfirmBookingResult>> ConfirmBooking(
        Guid id,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return BadRequest(new { error = "The 'Idempotency-Key' header is required for this operation." });

        var result = await _mediator.Send(new ConfirmBookingCommand(id, idempotencyKey), ct);
        return Ok(result);
    }

    /// <summary>
    /// Cancels a booking. Releases reserved seats back to the event.
    /// </summary>
    /// <param name="id">The booking ID.</param>
    /// <param name="idempotencyKey">Idempotency key header (required).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>204 No Content.</returns>
    [HttpPost("{id}/cancel")]
    public async Task<IActionResult> CancelBooking(
        Guid id,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return BadRequest(new { error = "The 'Idempotency-Key' header is required for this operation." });

        await _mediator.Send(new CancelBookingCommand(id, idempotencyKey), ct);
        return NoContent();
    }

    /// <summary>
    /// Retrieves full booking details by ID.
    /// </summary>
    /// <param name="id">The booking ID.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 OK with the booking details.</returns>
    [HttpGet("{id:guid}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BookingDto))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingDto>> GetBookingById(Guid id, CancellationToken ct)
    {
        return Ok(await _mediator.Send(new GetBookingByIdQuery(id), ct));
    }

    /// <summary>
    /// Returns a paginated list of the current user's bookings.
    /// </summary>
    /// <param name="pageNumber">Page number (1-based).</param>
    /// <param name="pageSize">Number of items per page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 OK with a paginated list of booking summaries.</returns>
    [HttpGet]
    public async Task<ActionResult<PaginatedList<BookingSummaryDto>>> GetMyBookings(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var userId = _currentUserService.GetRequiredUserId();
        var query = new GetMyBookingsQuery(userId, pageNumber, pageSize);
        var result = await _mediator.Send(query, ct);
        return Ok(result);
    }
}