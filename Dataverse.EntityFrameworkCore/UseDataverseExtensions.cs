using Dataverse.EntityFrameworkCore.Auth;
using Dataverse.EntityFrameworkCore.Transport;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Dataverse.EntityFrameworkCore;

/// <summary>
/// Entry point for registering Dataverse as the EF Core database provider.
/// </summary>
/// <remarks>
/// <para>
/// This replaces the standard <c>UseSqlServer</c> call. Under the hood it:
/// </para>
/// <list type="number">
/// <item>Validates and stores <see cref="DataverseConnectionOptions"/> via <see cref="DataverseOptionsExtension"/>.</item>
/// <item>Configures the InMemory provider for EF Core model building and validation
/// (all real data access goes through Dataverse HTTP APIs, not SQL).</item>
/// <item>Registers auth (<see cref="IDataverseTokenProvider"/>), transport handlers,
/// and <see cref="IHttpClientFactory"/> via <see cref="DataverseOptionsExtension.ApplyServices"/>.</item>
/// </list>
/// <para>
/// Usage:
/// <code>
/// services.AddDbContext&lt;MyContext&gt;(options => options.UseDataverse(dataverse =>
/// {
///     dataverse.ResourceUrl = "https://org.crm.dynamics.com";
///     dataverse.ClientId = "...";
///     dataverse.ClientSecret = "...";
///     dataverse.TenantId = "...";
/// }));
/// </code>
/// </para>
/// </remarks>
public static class UseDataverseExtensions
{
    /// <summary>
    /// Configures a <see cref="DbContext"/> to use Dataverse as its backing store.
    /// </summary>
    /// <param name="optionsBuilder">The options builder from <c>AddDbContext</c> or <c>OnConfiguring</c>.</param>
    /// <param name="configure">
    /// Delegate to populate <see cref="DataverseConnectionOptions"/>. At minimum,
    /// <see cref="DataverseConnectionOptions.ResourceUrl"/> must be set.
    /// For client-secret auth, <see cref="DataverseConnectionOptions.ClientId"/>,
    /// <see cref="DataverseConnectionOptions.ClientSecret"/>, and
    /// <see cref="DataverseConnectionOptions.TenantId"/> are also required.
    /// </param>
    public static DbContextOptionsBuilder UseDataverse(
        this DbContextOptionsBuilder optionsBuilder,
        Action<DataverseConnectionOptions> configure)
    {
        var options = new DataverseConnectionOptions();
        configure(options);
        options.Validate();

        var extension = new DataverseOptionsExtension(options);
        ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(extension);

        // InMemory is used for model building/validation only.
        // All query and save operations are intercepted by DataverseDbContext.
        optionsBuilder.UseInMemoryDatabase($"Dataverse_{options.ResourceUrl}");

        return optionsBuilder;
    }
}
