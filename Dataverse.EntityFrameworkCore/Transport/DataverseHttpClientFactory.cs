using Dataverse.EntityFrameworkCore.Auth;
using Dataverse.EntityFrameworkCore.Transport;

namespace Dataverse.EntityFrameworkCore.Transport;

/// <summary>
/// Creates and caches a configured <see cref="HttpClient"/> with the full
/// Dataverse message handler pipeline.
/// </summary>
/// <remarks>
/// <para>
/// The handler pipeline (outermost to innermost):
/// </para>
/// <list type="number">
/// <item><see cref="RetryHandler"/> — retries on 429 and 5xx with exponential backoff.</item>
/// <item><see cref="CorrelationIdHandler"/> — stamps <c>x-ms-correlation-id</c> for telemetry.</item>
/// <item><see cref="Auth.TokenRefreshHandler"/> — acquires and attaches a Bearer token.</item>
/// <item><see cref="HttpClientHandler"/> — sends the actual HTTP request.</item>
/// </list>
/// <para>
/// The <see cref="HttpClient"/> is created once and reused for the lifetime of the
/// <see cref="DataverseDbContext"/> (the factory is registered as a singleton).
/// <see cref="HttpClient.BaseAddress"/> is set to <see cref="DataverseConnectionOptions.ServiceRoot"/>,
/// so callers only need to provide relative paths like <c>"$batch"</c> or <c>"accounts?fetchXml=..."</c>.
/// </para>
/// </remarks>
internal class DataverseHttpClientFactory : IHttpClientFactory
{
    private readonly DataverseConnectionOptions _options;
    private readonly IDataverseTokenProvider _tokenProvider;
    private HttpClient? _client;

    public DataverseHttpClientFactory(DataverseConnectionOptions options, IDataverseTokenProvider tokenProvider)
    {
        _options = options;
        _tokenProvider = tokenProvider;
    }

    /// <inheritdoc />
    public HttpClient CreateClient(string name)
    {
        if (_client is not null) return _client;

        var handler = CreateHandlerPipeline();
        _client = new HttpClient(handler)
        {
            BaseAddress = new Uri(_options.ServiceRoot),
            Timeout = _options.Timeout
        };
        return _client;
    }

    /// <summary>
    /// Builds the handler chain from the inside out.
    /// The innermost handler (<see cref="HttpClientHandler"/>) performs the actual HTTP call.
    /// Each subsequent wrapper adds a cross-cutting concern.
    /// </summary>
    private HttpMessageHandler CreateHandlerPipeline()
    {
        HttpMessageHandler handler = new HttpClientHandler();

        // Innermost: Bearer token
        handler = new TokenRefreshHandler(_tokenProvider, _options) { InnerHandler = handler };

        // Middle: correlation ID
        handler = new CorrelationIdHandler { InnerHandler = handler };

        // Outer: retry on transient failures
        handler = new RetryHandler(_options.RetryOptions) { InnerHandler = handler };

        return handler;
    }
}
