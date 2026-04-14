using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace EventTicketing.Application.UnitTests.Handlers
{
    public class ConfirmBookingCommandHandlerTests : IDisposable
    {
        private readonly AppDbContext _context;
        private readonly ConfirmBookingCommandHandler _handler;

        public ConfirmBookingCommandHandlerTests()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
            _context = new AppDbContext(options);
            _handler = new ConfirmBookingCommandHandler(_context);
        }

        private void InitializeRowVersion(TicketType ticketType)
        {
            var property = typeof(TicketType).GetProperty("RowVersion");
            property?.SetValue(ticketType, new byte[8]);
        }

        public void Dispose()
        {
            _context.Database.EnsureDeleted();
            _context.Dispose();
        }
    }
}