namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Responsible for applying database migrations and seeding initial data.
/// </summary>
public interface IDbInitializer
{
    /// <summary>
    /// Applies pending schema migrations and seeds roles/admin user.
    /// Acquires an advisory lock to prevent concurrent execution.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Seeds only the basic reference data (roles, admin user) without
    /// touching the schema. Used in integration tests after a database reset.
    /// </summary>
    Task SeedAsync();
}