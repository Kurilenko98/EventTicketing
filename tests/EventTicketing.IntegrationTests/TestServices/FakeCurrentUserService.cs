using EventTicketing.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace EventTicketing.IntegrationTests.TestServices;

public class FakeCurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor? _httpContextAccessor;
    private Guid _explicitUserId;
    private bool _hasExplicitUser;
    private bool _explicitIsAuthenticated = true;
    private List<string> _explicitRoles = new();

    public FakeCurrentUserService(IHttpContextAccessor? httpContextAccessor = null)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    // Основные члены интерфейса
    public Guid UserId => GetEffectiveUserId();
    public bool IsAuthenticated => _hasExplicitUser ? _explicitIsAuthenticated :
        (_httpContextAccessor?.HttpContext?.User?.Identity?.IsAuthenticated ?? false);

    public Guid GetRequiredUserId()
    {
        var userId = UserId;
        if (!IsAuthenticated || userId == Guid.Empty)
            throw new UnauthorizedAccessException("User is not authenticated.");
        return userId;
    }

    public bool IsInRole(string role)
    {
        if (_hasExplicitUser) return _explicitRoles.Contains(role);
        return _httpContextAccessor?.HttpContext?.User?.IsInRole(role) ?? false;
    }

    // Вспомогательные методы для тестов
    public void SetUser(Guid userId, bool isAuthenticated = true, params string[] roles)
    {
        _explicitUserId = userId;
        _hasExplicitUser = true;
        _explicitIsAuthenticated = isAuthenticated;
        _explicitRoles = new List<string>(roles);
    }

    public void ClearExplicitUser()
    {
        _hasExplicitUser = false;
    }

    private Guid GetEffectiveUserId()
    {
        if (_hasExplicitUser) return _explicitUserId;
        // Извлекаем из HTTP-контекста, если есть
        var userIdClaim = _httpContextAccessor?.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                          ?? _httpContextAccessor?.HttpContext?.User?.FindFirst("sub")?.Value;
        return userIdClaim != null && Guid.TryParse(userIdClaim, out var uid) ? uid : Guid.Empty;
    }
}