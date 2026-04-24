using EventTicketing.Domain.Constants;
using Hangfire.Dashboard;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EventTicketing.Infrastructure.Auth
{
    public class HangfireAuthorizationFilter : IDashboardAuthorizationFilter
    {
        public bool Authorize(DashboardContext context)
        {
            var httpContext = context.GetHttpContext();

            // Пользователь должен быть аутентифицирован
            if (httpContext.User?.Identity?.IsAuthenticated != true)
                return false;

            // Проверяем наличие роли Admin
            return httpContext.User.IsInRole(Roles.Admin);
        }
    }

}
