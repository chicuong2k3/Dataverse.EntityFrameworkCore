using Azure.Identity;

namespace Dataverse.EntityFrameworkCore.Auth;

/// <summary>
/// Acquires tokens using <see cref="DefaultAzureCredential"/> from Azure.Identity.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="DefaultAzureCredential"/> tries the following credential sources in order:
/// EnvironmentCredential, WorkloadIdentityCredential, ManagedIdentityCredential,
/// SharedTokenCacheCredential, VisualStudioCredential, VisualStudioCodeCredential,
/// AzureCliCredential, AzurePowerShellCredential, and AzureDeveloperCliCredential.
/// </para>
/// <para>
/// This provider is ideal for local development (Azure CLI / Visual Studio) and
/// Azure-hosted environments (managed identity / workload identity).
/// </para>
/// </remarks>
internal class DefaultCredentialTokenProvider : IDataverseTokenProvider
{
    private readonly DefaultAzureCredential _credential;

    /// <summary>
    /// Initializes a new instance with a <see cref="DefaultAzureCredential"/>.
    /// </summary>
    /// <param name="options">Connection options (not directly used — the credential
    /// resolves its own identity from the environment).</param>
    public DefaultCredentialTokenProvider(DataverseConnectionOptions options)
    {
        _credential = new DefaultAzureCredential();
    }

    /// <inheritdoc />
    public async Task<TokenResult> AcquireTokenAsync(string resourceUrl, CancellationToken cancellationToken)
    {
        var context = new Azure.Core.TokenRequestContext(
            new[] { $"{resourceUrl}/.default" });
        var token = await _credential.GetTokenAsync(context, cancellationToken);
        return new TokenResult(token.Token, token.ExpiresOn);
    }
}
