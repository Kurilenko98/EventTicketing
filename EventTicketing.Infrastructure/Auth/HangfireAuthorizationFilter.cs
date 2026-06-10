using EventTicketing.Domain.Constants;
using Hangfire.Dashboard;

namespace EventTicketing.Infrastructure.Auth
{
    /// <summary>
    /// Restricts the Hangfire Dashboard to users with the Admin role.
    /// </summary>
    public class HangfireAuthorizationFilter : IDashboardAuthorizationFilter
    {
        /// <inheritdoc/>
        public bool Authorize(DashboardContext context)
        {
            var httpContext = context.GetHttpContext();
            if (httpContext.User?.Identity?.IsAuthenticated != true)
                return false;

            return httpContext.User.IsInRole(Roles.Admin);
        }
    }
}