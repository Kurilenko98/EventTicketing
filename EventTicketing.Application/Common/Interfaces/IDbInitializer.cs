namespace EventTicketing.Application.Common.Interfaces;

public interface IDbInitializer
{
    /// <summary>
    /// Full cycle: rolling out schema migrations + seeding initial data. Called at application startup.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Only seeding of basic data (roles, system users). Called in tests after resetting the database state.
    /// </summary>
    Task SeedAsync();
}