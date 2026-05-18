namespace Dataverse.EntityFrameworkCore.Transport;

/// <summary>
/// DelegatingHandler that stamps every outbound request with a unique
/// correlation ID for server-side telemetry and troubleshooting.
/// </summary>
/// <remarks>
/// <para>
/// Dataverse uses the <c>x-ms-correlation-id</c> header to correlate
/// server-side logs for a single client operation. Including this header
/// makes it possible to trace a failed request end-to-end by searching
/// Dataverse diagnostics with this GUID.
/// </para>
/// <para>
/// Position in the handler pipeline: sits between <see cref="RetryHandler"/>
/// (outer) and <see cref="Auth.TokenRefreshHandler"/> (inner). A new GUID
/// is generated on each send — if <see cref="RetryHandler"/> retries,
/// the retry gets a fresh correlation ID.
/// </para>
/// </remarks>
internal class CorrelationIdHandler : DelegatingHandler
{
    /// <inheritdoc />
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Add("x-ms-correlation-id", Guid.NewGuid().ToString());
        return base.SendAsync(request, cancellationToken);
    }
}
