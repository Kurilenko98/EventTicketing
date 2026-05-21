using EventTicketing.Application.Common.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace EventTicketing.Infrastructure.Identity;
    public class ApplicationUser : IdentityUser<Guid>, IApplicationUser
    {
        public string FullName { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; }
    }

