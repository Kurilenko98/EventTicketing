using EventTicketing.Domain.Entities;
using System.Reflection;

namespace EventTicketing.Application.UnitTests.Helpers
{
    public static class TestDataHelper
    {
        private static readonly PropertyInfo? XminProperty = typeof(TicketType).GetProperty("xmin");

        public static void SetXmin(TicketType ticketType, uint value = 1)
        {
            XminProperty?.SetValue(ticketType, value);
        }
    }
}