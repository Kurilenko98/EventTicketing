// EventTicketing.Presentation/Controllers/EventsController.cs
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using EventTicketing.Application.Features.Events.Commands;
using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Domain.Constants;
using EventTicketing.Presentation.Models.Requests;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicketing.Presentation.Controllers;

/// <summary>
/// Event management. Public read access; create/edit/delete for Organizer and Admin.
/// </summary>
[Route("api/[controller]")]
[ApiController]
[Authorize]
public class EventsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUserService _currentUserService;

    /// <summary>
    /// Initializes a new instance of the <see cref="EventsController"/> class.
    /// </summary>
    /// <param name="mediator">The MediatR instance.</param>
    /// <param name="currentUserService">Service for current user information.</param>
    public EventsController(IMediator mediator, ICurrentUserService currentUserService)
    {
        _mediator = mediator;
        _currentUserService = currentUserService;
    }

    /// <summary>
    /// Retrieves a paginated list of events with optional filters.
    /// </summary>
    /// <param name="request">Filter and pagination parameters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 OK with a paginated list of events.</returns>
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<PaginatedList<EventDto>>> GetEvents([FromQuery] GetEventsRequest request, CancellationToken ct)
    {
        var query = new GetEventsQuery(
            request.PageNumber,
            request.PageSize,
            request.SearchTerm,
            request.FromDate,
            request.ToDate,
            request.Location);

        var result = await _mediator.Send(query, ct);
        return Ok(result);
    }

    /// <summary>
    /// Retrieves detailed information about a single event, including ticket types and remaining quantities.
    /// </summary>
    /// <param name="id">The event ID.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 OK with event details.</returns>
    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<ActionResult<EventDetailDto>> GetEvent(Guid id, CancellationToken ct)
    {
        var result = await _mediator.Send(new GetEventByIdQuery(id), ct);
        return Ok(result);
    }

    /// <summary>
    /// Creates a new event. Organizer/Admin only.
    /// </summary>
    /// <param name="request">The event details.</param>
    /// <param name="idempotencyKey">The idempotency key header (required).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>201 Created with the new event ID.</returns>
    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Organizer}")]
    public async Task<ActionResult<Guid>> CreateEvent(
        [FromBody] CreateEventRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return BadRequest(new { error = "The 'Idempotency-Key' header is required for this operation." });
        }

        var userId = _currentUserService.GetRequiredUserId();

        var command = new CreateEventCommand(
            userId,
            request.Title,
            request.Description,
            request.StartDate,
            request.EndDate,
            request.Location,
            request.TicketTypes.Select(t => new TicketTypeInput(t.Name, t.Price, t.Quantity)).ToList(),
            idempotencyKey);

        var id = await _mediator.Send(command, ct);
        return CreatedAtAction(nameof(GetEvent), new { id }, id);
    }

    /// <summary>
    /// Updates an existing event. Organizer/Admin only.
    /// </summary>
    /// <param name="id">The event ID.</param>
    /// <param name="request">The updated event details.</param>
    /// <param name="idempotencyKey">Idempotency key header (required).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>204 No Content.</returns>
    [HttpPut("{id}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Organizer}")]
    public async Task<IActionResult> UpdateEvent(
        Guid id,
        [FromBody] UpdateEventRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return BadRequest(new { error = "The 'Idempotency-Key' header is required for this operation." });

        var command = new UpdateEventCommand(
            id,
            request.Title,
            request.Description,
            request.StartDate,
            request.EndDate,
            request.Location,
            request.TicketTypes
                .Select(t => new TicketTypeCommandInput(t.Id, t.Name, t.Price, t.Quantity))
                .ToList(),
            idempotencyKey);

        await _mediator.Send(command, ct);
        return NoContent();
    }

    /// <summary>
    /// Deletes an event. Organizer/Admin only. Fails if bookings already exist.
    /// </summary>
    /// <param name="id">The event ID.</param>
    /// <param name="idempotencyKey">Idempotency key header (required).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>204 No Content.</returns>
    [HttpDelete("{id}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Organizer}")]
    public async Task<IActionResult> DeleteEvent(
        Guid id,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return BadRequest(new { error = "The 'Idempotency-Key' header is required for this operation." });

        await _mediator.Send(new DeleteEventCommand(id, idempotencyKey), ct);
        return NoContent();
    }
}