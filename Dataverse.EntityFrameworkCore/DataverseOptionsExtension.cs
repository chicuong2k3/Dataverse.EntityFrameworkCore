using Dataverse.EntityFrameworkCore.Auth;
using Dataverse.EntityFrameworkCore.Transport;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Dataverse.EntityFrameworkCore;

/// <summary>
/// EF Core options extension that wires Dataverse-specific services
/// into the EF internal service provider.
/// </summary>
/// <remarks>
/// Created by <see cref="UseDataverseExtensions.UseDataverse"/> and
/// stored in <see cref="Microsoft.EntityFrameworkCore.DbContextOptions"/>.
/// When EF builds its internal service provider, it calls
/// <see cref="ApplyServices"/> to register:
/// <list type="bullet">
/// <item><see cref="DataverseConnectionOptions"/> — singleton, the connection config.</item>
/// <item><see cref="IDataverseTokenProvider"/> — singleton, token acquisition.</item>
/// <item><see cref="IHttpClientFactory"/> — singleton, creates HttpClient with handler pipeline.</item>
/// </list>
/// </remarks>
public class DataverseOptionsExtension : IDbContextOptionsExtension
{
    /// <summary>
    /// The validated connection options provided by the consumer.
    /// </summary>
    public DataverseConnectionOptions ConnectionOptions { get; }

    /// <summary>
    /// Creates a new extension from user-provided options.
    /// </summary>
    public DataverseOptionsExtension(DataverseConnectionOptions options)
    {
        ConnectionOptions = options;
    }

    /// <summary>
    /// Copy constructor used by EF Core when cloning options.
    /// </summary>
    public DataverseOptionsExtension(DataverseOptionsExtension copyFrom)
    {
        ConnectionOptions = copyFrom.ConnectionOptions;
    }

    /// <inheritdoc />
    public DbContextOptionsExtensionInfo Info => new ExtensionInfo(this);

    /// <summary>
    /// Registers Dataverse services into the EF internal service collection.
    /// Called once when the DbContext's internal service provider is built.
    /// </summary>
    public void ApplyServices(IServiceCollection services)
    {
        services.AddSingleton(ConnectionOptions);

        // Register token provider based on auth method.
        // All three providers are fully implemented: ClientSecret, Certificate, and DefaultAzureCredential.
        services.AddSingleton<IDataverseTokenProvider>(sp =>
        {
            return ConnectionOptions.AuthMethod switch
            {
                DataverseAuthMethod.ClientSecret => new ClientSecretTokenProvider(ConnectionOptions),
                DataverseAuthMethod.Certificate => new CertificateTokenProvider(ConnectionOptions),
                DataverseAuthMethod.DefaultAzureCredential => new DefaultCredentialTokenProvider(ConnectionOptions),
                _ => throw new NotSupportedException($"Auth method {ConnectionOptions.AuthMethod} not yet implemented.")
            };
        });

        // Register HTTP client factory that builds the handler pipeline
        services.AddSingleton<IHttpClientFactory>(sp =>
        {
            var tokenProvider = sp.GetRequiredService<IDataverseTokenProvider>();
            return new DataverseHttpClientFactory(ConnectionOptions, tokenProvider);
        });
    }

    /// <inheritdoc />
    public void Validate(IDbContextOptions options)
    {
        ConnectionOptions.Validate();
    }

    private DataverseOptionsExtension Clone() => new(this);

    private sealed class ExtensionInfo : DbContextOptionsExtensionInfo
    {
        private new DataverseOptionsExtension Extension => (DataverseOptionsExtension)base.Extension;

        public ExtensionInfo(DataverseOptionsExtension extension) : base(extension) { }

        public override bool IsDatabaseProvider => false;
        public override string LogFragment => $"Dataverse: {Extension.ConnectionOptions.ResourceUrl}";

        public override int GetServiceProviderHashCode()
        {
            var hc = new HashCode();
            hc.Add(Extension.ConnectionOptions.ResourceUrl);
            hc.Add(Extension.ConnectionOptions.ClientId);
            return hc.ToHashCode();
        }

        public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
        {
            debugInfo["Dataverse:ResourceUrl"] = Extension.ConnectionOptions.ResourceUrl;
        }

        public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other)
            => other is ExtensionInfo;
    }
}
