using Dataverse.EntityFrameworkCore.Auth;

namespace Dataverse.EntityFrameworkCore.Tests.Auth;

/// <summary>
/// Integration tests that verify token acquisition against a real Dataverse environment.
/// </summary>
/// <remarks>
/// <para>
/// These tests require valid Dataverse credentials. To run them, update the constants
/// below with your own Azure AD app registration details:
/// </para>
/// <list type="bullet">
/// <item><c>ResourceUrl</c> — your Dataverse environment URL, e.g. <c>https://org.crm.dynamics.com</c>.</item>
/// <item><c>ClientId</c> — Azure AD application (client) ID.</item>
/// <item><c>ClientSecret</c> — client secret value for the app registration.</item>
/// <item><c>TenantId</c> — Azure AD tenant (directory) ID.</item>
/// </list>
/// <para>
/// If the constants are left as placeholders, the tests will fail at runtime with
/// an authentication error — that is expected behavior in CI/dev environments
/// without Dataverse access.
/// </para>
/// </remarks>
public class AuthTests
{
    /// <summary>
    /// Dataverse environment URL. Replace with your actual resource URL.
    /// </summary>
    private const string ResourceUrl = "https://your-org.crm.dynamics.com";

    /// <summary>
    /// Azure AD application (client) ID.
    /// </summary>
    private const string ClientId = "your-client-id";

    /// <summary>
    /// Client secret for the Azure AD application.
    /// </summary>
    private const string ClientSecret = "your-client-secret";

    /// <summary>
    /// Azure AD tenant (directory) ID.
    /// </summary>
    private const string TenantId = "your-tenant-id";

    /// <summary>
    /// X.509 certificate thumbprint for the Azure AD application.
    /// Used with <see cref="DataverseAuthMethod.Certificate"/>.
    /// </summary>
    private const string CertificateThumbprint = "your-certificate-thumbprint";

    /// <summary>
    /// Verifies that <see cref="ClientSecretTokenProvider"/> successfully acquires
    /// a non-empty access token from Azure AD for the configured Dataverse resource.
    /// </summary>
    [Fact]
    public async Task ClientSecretTokenProvider_AcquiresToken()
    {
        var options = new DataverseConnectionOptions
        {
            ResourceUrl = ResourceUrl,
            ClientId = ClientId,
            ClientSecret = ClientSecret,
            TenantId = TenantId,
            AuthMethod = DataverseAuthMethod.ClientSecret
        };

        var provider = new ClientSecretTokenProvider(options);
        var result = await provider.AcquireTokenAsync(ResourceUrl, CancellationToken.None);

        result.Should().NotBeNull();
        result.AccessToken.Should().NotBeNullOrEmpty();
    }

    /// <summary>
    /// Verifies that MSAL's in-memory token cache reuses the same access token
    /// across consecutive calls within the token's lifetime (no new network round-trip).
    /// </summary>
    /// <remarks>
    /// The same <see cref="ClientSecretTokenProvider"/> instance must be reused —
    /// creating a new instance destroys the in-memory cache and forces a fresh token.
    /// </remarks>
    [Fact]
    public async Task ClientSecretTokenProvider_ReusesToken_WhenNotExpired()
    {
        var options = new DataverseConnectionOptions
        {
            ResourceUrl = ResourceUrl,
            ClientId = ClientId,
            ClientSecret = ClientSecret,
            TenantId = TenantId,
            AuthMethod = DataverseAuthMethod.ClientSecret
        };

        var provider = new ClientSecretTokenProvider(options);
        var result1 = await provider.AcquireTokenAsync(ResourceUrl, CancellationToken.None);
        var result2 = await provider.AcquireTokenAsync(ResourceUrl, CancellationToken.None);

        // MSAL in-memory cache should return the same token if not expired
        result1.AccessToken.Should().Be(result2.AccessToken);
    }

    /// <summary>
    /// Verifies that <see cref="CertificateTokenProvider"/> successfully acquires
    /// a non-empty access token from Azure AD using an X.509 certificate from the
    /// CurrentUser/My certificate store.
    /// </summary>
    [Fact]
    public async Task CertificateTokenProvider_AcquiresToken()
    {
        var options = new DataverseConnectionOptions
        {
            ResourceUrl = ResourceUrl,
            ClientId = ClientId,
            TenantId = TenantId,
            CertificateThumbprint = CertificateThumbprint,
            AuthMethod = DataverseAuthMethod.Certificate
        };

        var provider = new CertificateTokenProvider(options);
        var result = await provider.AcquireTokenAsync(ResourceUrl, CancellationToken.None);

        result.Should().NotBeNull();
        result.AccessToken.Should().NotBeNullOrEmpty();
    }

    /// <summary>
    /// Verifies that <see cref="DefaultCredentialTokenProvider"/> successfully acquires
    /// a non-empty access token using the Azure Identity <c>DefaultAzureCredential</c> chain.
    /// </summary>
    [Fact]
    public async Task DefaultCredentialTokenProvider_AcquiresToken()
    {
        var options = new DataverseConnectionOptions
        {
            ResourceUrl = ResourceUrl,
            AuthMethod = DataverseAuthMethod.DefaultAzureCredential
        };

        var provider = new DefaultCredentialTokenProvider(options);
        var result = await provider.AcquireTokenAsync(ResourceUrl, CancellationToken.None);

        result.Should().NotBeNull();
        result.AccessToken.Should().NotBeNullOrEmpty();
    }
}
