using Microsoft.Identity.Client;

namespace Dataverse.EntityFrameworkCore.Auth;

/// <summary>
/// Provides OAuth2 access tokens for Dataverse API authentication.
/// </summary>
/// <remarks>
/// <para>
/// Implementations are registered as singletons via <see cref="DataverseOptionsExtension"/>.
/// The default implementation (<see cref="ClientSecretTokenProvider"/>) uses MSAL with
/// an in-memory token cache that automatically refreshes tokens before expiration.
/// </para>
/// <para>
/// Implement <see cref="IDataverseTokenProvider"/> when you need custom token acquisition
/// logic, such as certificate-based auth, managed identity, or a custom token store.
/// </para>
/// <para>
/// Implementations must be thread-safe — a single instance serves all concurrent requests.
/// </para>
/// </remarks>
public interface IDataverseTokenProvider
{
    /// <summary>
    /// Acquires an access token for the specified Dataverse resource.
    /// </summary>
    /// <param name="resourceUrl">
    /// The Dataverse resource URL (e.g. <c>https://org.crm.dynamics.com</c>).
    /// Used to construct the MSAL scope: <c>{resourceUrl}/.default</c>.
    /// </param>
    /// <param name="cancellationToken">Cancellation token for the token request.</param>
    /// <returns>
    /// An <see cref="AuthenticationResult"/> containing the access token, expiration,
    /// and associated metadata. MSAL's in-memory cache will reuse this result
    /// until the token approaches expiration.
    /// </returns>
    Task<AuthenticationResult> AcquireTokenAsync(string resourceUrl, CancellationToken cancellationToken);
}
