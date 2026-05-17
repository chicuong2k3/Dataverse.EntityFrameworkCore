using System.Net.Http.Headers;

namespace Dataverse.EntityFrameworkCore.Auth;

/// <summary>
/// DelegatingHandler that acquires a Bearer token and attaches it to every outbound request.
/// </summary>
/// <remarks>
/// <para>
/// This handler calls <see cref="IDataverseTokenProvider.AcquireTokenAsync"/> for each
/// HTTP request. The token provider's MSAL in-memory cache ensures a new token is only
/// fetched when the current one is expired — most calls return a cached token without
/// any network round-trip.
/// </para>
/// <para>
/// Position in the handler pipeline: this is the <b>innermost</b> handler (closest to the
/// wire). It receives the request after <see cref="Transport.RetryHandler"/> and
/// <see cref="Transport.CorrelationIdHandler"/> have processed it, and attaches the
/// <c>Authorization: Bearer ...</c> header just before the request hits the network.
/// </para>
/// </remarks>
internal class TokenRefreshHandler : DelegatingHandler
{
    private readonly IDataverseTokenProvider _tokenProvider;
    private readonly DataverseConnectionOptions _options;

    /// <param name="tokenProvider">Token provider — typically <see cref="ClientSecretTokenProvider"/>.</param>
    /// <param name="options">Connection options for the resource URL used to scope the token.</param>
    public TokenRefreshHandler(IDataverseTokenProvider tokenProvider, DataverseConnectionOptions options)
    {
        _tokenProvider = tokenProvider;
        _options = options;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var authResult = await _tokenProvider.AcquireTokenAsync(_options.ResourceUrl, cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", authResult.AccessToken);
        return await base.SendAsync(request, cancellationToken);
    }
}
