//using EventTicketing.Domain.Entities; // у нас пока нет полноценных сущностей, но оставим для будущего
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Persistence
{
    public class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>, IApplicationDbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        // Здесь позже добавятся DbSet для Event, TicketType и т.д.
        // public DbSet<Event> Events { get; set; }
        // public DbSet<TicketType> TicketTypes { get; set; }
        // public DbSet<Booking> Bookings { get; set; }
        // public DbSet<Ticket> Tickets { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            // Здесь будут дополнительные конфигурации сущностей
        }
    }
}