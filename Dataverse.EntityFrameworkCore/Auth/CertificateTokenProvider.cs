using System.Security.Cryptography.X509Certificates;
using Microsoft.Identity.Client;

namespace Dataverse.EntityFrameworkCore.Auth;

/// <summary>
/// Acquires tokens using MSAL with a client certificate (client credentials flow).
/// </summary>
/// <remarks>
/// The certificate is loaded from the CurrentUser/My certificate store by thumbprint.
/// Creates a single <see cref="IConfidentialClientApplication"/> with an in-memory token cache.
/// MSAL automatically refreshes tokens before they expire.
/// </remarks>
internal class CertificateTokenProvider : IDataverseTokenProvider
{
    private readonly IConfidentialClientApplication _app;

    /// <summary>
    /// Initializes a new instance backed by a certificate-based confidential client application.
    /// </summary>
    /// <param name="options">
    /// Connection options. <see cref="DataverseConnectionOptions.ClientId"/>,
    /// <see cref="DataverseConnectionOptions.CertificateThumbprint"/>, and
    /// <see cref="DataverseConnectionOptions.TenantId"/> must all be set.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when no certificate matching <paramref name="options"/>.<c>CertificateThumbprint</c>
    /// is found in the CurrentUser/My store.
    /// </exception>
    public CertificateTokenProvider(DataverseConnectionOptions options)
    {
        var thumbprint = options.CertificateThumbprint
            ?? throw new InvalidOperationException("CertificateThumbprint is required for Certificate auth.");

        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly);
        var certs = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false);
        if (certs.Count == 0)
            throw new InvalidOperationException(
                $"Certificate with thumbprint '{thumbprint}' not found in CurrentUser/My store.");

        _app = ConfidentialClientApplicationBuilder.Create(options.ClientId)
            .WithCertificate(certs[0])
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
