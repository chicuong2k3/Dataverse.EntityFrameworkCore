using System.Net;

namespace Dataverse.EntityFrameworkCore.Transport;

/// <summary>
/// DelegatingHandler that retries failed requests with exponential backoff.
/// </summary>
/// <remarks>
/// <para>
/// Two categories of failures trigger a retry:
/// </para>
/// <list type="bullet">
/// <item>
/// <b>429 (Too Many Requests)</b> — Uses the <c>Retry-After</c> response header if present,
/// otherwise falls back to exponential backoff: <c>BaseDelay × 2<sup>attempt</sup></c>.
/// </item>
/// <item>
/// <b>5xx (Server Error)</b> — Exponential backoff: <c>BaseDelay × 2<sup>attempt</sup></c>.
/// </item>
/// </list>
/// <para>
/// Position in the handler pipeline: this is the <b>outermost</b> handler (first to receive
/// the response). It wraps <see cref="CorrelationIdHandler"/> and
/// <see cref="Auth.TokenRefreshHandler"/>, so a retry re-attaches both the correlation ID
/// and a fresh Bearer token.
/// </para>
/// <para>
/// Because <see cref="HttpRequestMessage"/> can only be sent once, the original request is
/// cloned (method, URI, content, headers) before each retry.
/// </para>
/// </remarks>
internal class RetryHandler : DelegatingHandler
{
    private readonly DataverseRetryOptions _options;

    public RetryHandler(DataverseRetryOptions options)
    {
        _options = options;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        for (int attempt = 0; attempt <= _options.MaxRetries; attempt++)
        {
            var response = await base.SendAsync(request, cancellationToken);

            if (response.StatusCode == HttpStatusCode.TooManyRequests && attempt < _options.MaxRetries)
            {
                var retryAfter = response.Headers.RetryAfter?.Delta ?? _options.BaseDelay * Math.Pow(2, attempt);
                await Task.Delay(retryAfter, cancellationToken);
                request = await CloneRequestAsync(request);
                continue;
            }

            if ((int)response.StatusCode >= 500 && attempt < _options.MaxRetries)
            {
                await Task.Delay(_options.BaseDelay * Math.Pow(2, attempt), cancellationToken);
                request = await CloneRequestAsync(request);
                continue;
            }

            return response;
        }

        throw new HttpRequestException($"Request failed after {_options.MaxRetries + 1} attempts.");
    }

    /// <summary>
    /// Creates a deep-enough copy of the request for resubmission.
    /// Copies the method, URI, content body, content type, and all headers.
    /// </summary>
    private static async Task<HttpRequestMessage> CloneRequestAsync(HttpRequestMessage request)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri);

        if (request.Content != null)
        {
            var content = await request.Content.ReadAsByteArrayAsync();
            clone.Content = new ByteArrayContent(content);
            if (request.Content.Headers.ContentType != null)
                clone.Content.Headers.ContentType = request.Content.Headers.ContentType;
        }

        foreach (var header in request.Headers)
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);

        return clone;
    }
}
