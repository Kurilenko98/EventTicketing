//using EventTicketing.Application.Common.Interfaces;
//using EventTicketing.Domain.Constants;
//using EventTicketing.Domain.Entities;
//using EventTicketing.Domain.Exceptions;
//using MediatR;
//using Microsoft.EntityFrameworkCore;

//namespace EventTicketing.Application.Features.Bookings.Queries;

//public class GetBookingByIdQueryHandler : IRequestHandler<GetBookingByIdQuery, BookingDto>
//{
//    private readonly IReadDbContext _readDb;
//    private readonly ICurrentUserService _currentUserService;

//    public GetBookingByIdQueryHandler(IReadDbContext readDb, ICurrentUserService currentUserService)
//    {
//        _readDb = readDb;
//        _currentUserService = currentUserService;
//    }

//    public async Task<BookingDto> Handle(GetBookingByIdQuery request, CancellationToken cancellationToken)
//    {
//        var currentUserId = _currentUserService.GetRequiredUserId();
//        var isAdmin = _currentUserService.IsInRole(Roles.Admin);

//        var bookingData = await _readDb.Set<Booking>()
//            .Where(b => b.Id == request.BookingId)
//            .Select(b => new
//            {
//                b.UserId,
//                Dto = new BookingDto(
//                    b.Id,
//                    b.Status.ToString(),
//                    b.CreatedAt,
//                    b.ExpiresAt,
//                    b.Items.Select(i => new BookingItemDto(
//                        i.TicketType!.Id,
//                        i.TicketType!.Name,
//                        i.Quantity,
//                        i.TicketType!.Price)).ToList(),
//                    b.Tickets.Select(t => new TicketDto(t.TicketNumber, t.Status.ToString())).ToList()
//                )
//            })
//            .FirstOrDefaultAsync(cancellationToken);

//        if (bookingData == null)
//            throw new EntityNotFoundException(nameof(Booking), request.BookingId);

//        if (bookingData.UserId != currentUserId && !isAdmin)
//            throw new UnauthorizedDomainException("You do not have permission to manage this booking.");

//        return bookingData.Dto;
//    }
//}