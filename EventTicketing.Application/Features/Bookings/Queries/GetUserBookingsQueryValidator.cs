using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EventTicketing.Application.Features.Bookings.Queries
{
    public class GetUserBookingsQueryValidator : AbstractValidator<GetUserBookingsQuery>
    {
        public GetUserBookingsQueryValidator()
        {
            RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        }
    }

}
