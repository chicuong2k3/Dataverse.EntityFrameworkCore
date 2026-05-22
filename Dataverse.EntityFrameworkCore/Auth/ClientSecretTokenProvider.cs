using Microsoft.Identity.Client;

namespace Dataverse.EntityFrameworkCore.Auth;

/// <summary>
/// Acquires tokens using the OAuth2 client credentials flow (client ID + secret).
/// </summary>
/// <remarks>
/// Creates a single <see cref="IConfidentialClientApplication"/> with an in-memory token cache.
/// MSAL automatically refreshes tokens before they expire, so subsequent calls to
/// <see cref="AcquireTokenAsync"/> within the token's lifetime return the cached token
/// without a network round-trip.
/// </remarks>
internal class ClientSecretTokenProvider : IDataverseTokenProvider
{
    private readonly IConfidentialClientApplication _app;

    /// <summary>
    /// Initializes a new instance backed by a client-secret confidential client application.
    /// </summary>
    /// <param name="options">
    /// Connection options. <see cref="DataverseConnectionOptions.ClientId"/>,
    /// <see cref="DataverseConnectionOptions.ClientSecret"/>, and
    /// <see cref="DataverseConnectionOptions.TenantId"/> must all be set.
    /// </param>
    public ClientSecretTokenProvider(DataverseConnectionOptions options)
    {
        _app = ConfidentialClientApplicationBuilder.Create(options.ClientId)
            .WithClientSecret(options.ClientSecret)
            .WithAuthority(new Uri($"https://login.microsoftonline.com/{options.TenantId}"))
            .Build();
    }

    /// <inheritdoc />
    public async Task<TokenResult> AcquireTokenAsync(string resourceUrl, CancellationToken cancellationToken)
    {
        var result = await _app.AcquireTokenForClient(new[] { $"{resourceUrl}/.default" })
                         .ExecuteAsync(cancellationToken);
        return new TokenResult(result.AccessToken, result.ExpiresOn);
    }
}
