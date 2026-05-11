using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using EventTicketing.Application.Features.Events.Commands;
using EventTicketing.Application.Features.Events.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicketing.Presentation.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class EventsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUserService _currentUserService;

    public EventsController(IMediator mediator, ICurrentUserService currentUserService)
    {
        _mediator = mediator;
        _currentUserService = currentUserService;
    }


    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<PaginatedList<EventDto>>> GetEvents([FromQuery] GetEventsQuery query)
    {
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<ActionResult<EventDetailDto>> GetEvent(Guid id)
    {
        var result = await _mediator.Send(new GetEventByIdQuery(id));
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = "Admin,Organizer")]
    public async Task<ActionResult<Guid>> CreateEvent([FromBody] CreateEventRequest request)
    {
        var userId = _currentUserService.GetRequiredUserId();
        if (userId == Guid.Empty)
            return Unauthorized("User not authenticated.");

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

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin,Organizer")]
    public async Task<IActionResult> UpdateEvent(Guid id, [FromBody] UpdateEventCommand command)
    {
        if (id != command.Id)
            return BadRequest("ID mismatch");
        await _mediator.Send(command);
        return NoContent();
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin,Organizer")]
    public async Task<IActionResult> DeleteEvent(Guid id)
    {
        await _mediator.Send(new DeleteEventCommand(id));
        return NoContent();
    }
}
// В файле EventsController.cs
public record CreateEventRequest(
    string Title,
    string Description,
    DateTime StartDate,
    DateTime EndDate,
    string Location,
    List<TicketTypeInput> TicketTypes);