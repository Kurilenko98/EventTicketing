namespace EventTicketing.Application.Common.Interfaces
{
    public interface IJwtTokenGenerator
    {
        string GenerateToken(IApplicationUser user, IList<string> roles);
    }
}