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

    /// <summary>Initializes a new instance of the <see cref="EventsController"/> class.</summary>
    public EventsController(IMediator mediator, ICurrentUserService currentUserService)
    {
        _mediator = mediator;
        _currentUserService = currentUserService;
    }

    /// <summary>
    /// List events with pagination and optional filters.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<PaginatedList<EventDto>>> GetEvents([FromQuery] GetEventsQuery query)
    {
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    /// <summary>
    /// Get event details including ticket types and remaining availability.
    /// </summary>
    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<ActionResult<EventDetailDto>> GetEvent(Guid id)
    {
        var result = await _mediator.Send(new GetEventByIdQuery(id));
        return Ok(result);
    }

    /// <summary>
    /// Create a new event (Organizer/Admin only).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Organizer}")]
    public async Task<ActionResult<Guid>> CreateEvent([FromBody] CreateEventRequest request)
    {
        var userId = _currentUserService.GetRequiredUserId();
        var command = new CreateEventCommand(
            userId,
            request.Title,
            request.Description,
            request.StartDate,
            request.EndDate,
            request.Location,
            request.TicketTypes);

        var id = await _mediator.Send(command);
        return CreatedAtAction(nameof(GetEvent), new { id }, id);
    }

    /// <summary>
    /// Update an existing event (Organizer/Admin only).
    /// </summary>
    [HttpPut("{id}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Organizer}")]
    public async Task<IActionResult> UpdateEvent(Guid id, [FromBody] UpdateEventRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
    {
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
            idempotencyKey ?? string.Empty);

        await _mediator.Send(command);
        return NoContent();
    }

    /// <summary>
    /// Delete an event (Organizer/Admin only). Fails if bookings already exist.
    /// </summary>
    [HttpDelete("{id}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Organizer}")]
    public async Task<IActionResult> DeleteEvent(
    Guid id,
    [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
    {
        await _mediator.Send(new DeleteEventCommand(id, idempotencyKey ?? string.Empty));
        return NoContent();
    }
}