using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EventTicketing.Infrastructure.Persistence;
//using EventTicketing.Domain.Entities; // Мы ещё не создали сущность Event, пока заглушка

namespace EventTicketing.Presentation.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize] // Все методы требуют аутентификации
    public class EventsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public EventsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        [AllowAnonymous] // Список мероприятий может видеть любой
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
        [Authorize(Roles = "Admin,Organizer")] // Только админ и организатор могут создавать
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