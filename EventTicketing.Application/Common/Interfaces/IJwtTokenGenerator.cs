using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Common.Interfaces
{
    public interface IJwtTokenGenerator
    {
        string GenerateToken(IdentityUser<Guid> user, IList<string> roles);
    }
}