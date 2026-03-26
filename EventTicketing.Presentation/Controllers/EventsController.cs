using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EventTicketing.Application.Common.Interfaces;
// using EventTicketing.Infrastructure.Persistence; // больше не нужен

namespace EventTicketing.Presentation.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class EventsController : ControllerBase
    {
        private readonly IApplicationDbContext _context;

        public EventsController(IApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetEvents()
        {
            // Заглушка: пока вернём пустой список
            return Ok(new List<object>());
        }

        [HttpGet("{id}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetEvent(Guid id)
        {
            // Заглушка
            return NotFound();
        }

        [HttpPost]
        [Authorize(Roles = "Admin,Organizer")]
        public async Task<IActionResult> CreateEvent([FromBody] object eventDto)
        {
            // Заглушка
            return Ok();
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Admin,Organizer")]
        public async Task<IActionResult> UpdateEvent(Guid id, [FromBody] object eventDto)
        {
            // Заглушка
            return NoContent();
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin,Organizer")]
        public async Task<IActionResult> DeleteEvent(Guid id)
        {
            // Заглушка
            return NoContent();
        }
    }
}