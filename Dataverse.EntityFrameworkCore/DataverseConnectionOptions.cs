namespace Dataverse.EntityFrameworkCore;

/// <summary>
/// Authentication method used to acquire tokens for Dataverse API access.
/// </summary>
public enum DataverseAuthMethod
{
    /// <summary>
    /// OAuth2 client credentials flow using a client ID and secret.
    /// Requires <see cref="DataverseConnectionOptions.ClientId"/>,
    /// <see cref="DataverseConnectionOptions.ClientSecret"/>, and
    /// <see cref="DataverseConnectionOptions.TenantId"/>.
    /// </summary>
    ClientSecret,

    /// <summary>
    /// Certificate-based client credentials flow (not yet implemented).
    /// Requires <see cref="DataverseConnectionOptions.ClientId"/>,
    /// <see cref="DataverseConnectionOptions.TenantId"/>, and
    /// <see cref="DataverseConnectionOptions.CertificateThumbprint"/>.
    /// </summary>
    Certificate,

    /// <summary>
    /// Azure DefaultAzureCredential chain — tries managed identity, environment
    /// variables, Visual Studio, and Azure CLI in order (not yet implemented).
    /// </summary>
    DefaultAzureCredential
}

/// <summary>
/// Connection and authentication configuration for a Dataverse environment.
/// </summary>
/// <remarks>
/// <para>
/// Configure via <c>optionsBuilder.UseDataverse(opt => { ... })</c>.
/// Properties are set by the configuration delegate and then validated by
/// <see cref="Validate"/> before the provider starts.
/// </para>
/// <para>
/// <see cref="ServiceRoot"/> and <see cref="Authority"/> are computed properties
/// derived from the values you set — you don't need to configure them directly.
/// </para>
/// </remarks>
public class DataverseConnectionOptions
{
    /// <summary>
    /// The root URL of your Dataverse environment.
    /// </summary>
    /// <example>https://org.crm.dynamics.com</example>
    public string ResourceUrl { get; set; } = string.Empty;

    /// <summary>
    /// Dataverse Web API version. Defaults to <c>v9.2</c>.
    /// </summary>
    /// <remarks>
    /// Changing this affects the <see cref="ServiceRoot"/> path used for all HTTP requests.
    /// </remarks>
    public string ApiVersion { get; set; } = "v9.2";

    /// <summary>
    /// The authentication mechanism used to obtain tokens.
    /// </summary>
    /// <remarks>
    /// All three methods are fully implemented: ClientSecret, Certificate, and DefaultAzureCredential.
    /// </remarks>
    public DataverseAuthMethod AuthMethod { get; set; } = DataverseAuthMethod.ClientSecret;

    /// <summary>
    /// Azure AD application (client) ID. Required for
    /// <see cref="DataverseAuthMethod.ClientSecret"/> and
    /// <see cref="DataverseAuthMethod.Certificate"/>.
    /// </summary>
    public string? ClientId { get; set; }

    /// <summary>
    /// Client secret value for <see cref="DataverseAuthMethod.ClientSecret"/>.
    /// Treat this as a secret — do not hard-code or commit to source control.
    /// </summary>
    public string? ClientSecret { get; set; }

    /// <summary>
    /// Azure AD tenant ID (directory ID) or verified domain name.
    /// </summary>
    /// <remarks>
    /// Used to construct the authority URL:
    /// <c>https://login.microsoftonline.com/{TenantId}/oauth2/v2.0/token</c>
    /// </remarks>
    public string? TenantId { get; set; }

    /// <summary>
    /// Thumbprint of the certificate stored in the local machine or current user
    /// certificate store. Only used when <see cref="AuthMethod"/> is
    /// <see cref="DataverseAuthMethod.Certificate"/> (not yet implemented).
    /// </summary>
    public string? CertificateThumbprint { get; set; }

    /// <summary>
    /// HTTP timeout for all Dataverse API calls. Defaults to 30 seconds.
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Retry behavior for transient failures (429 rate-limit and 5xx server errors).
    /// </summary>
    public DataverseRetryOptions RetryOptions { get; set; } = new();

    /// <summary>
    /// Computed Azure AD authority URL for token acquisition.
    /// </summary>
    public string Authority => $"https://login.microsoftonline.com/{TenantId}/oauth2/v2.0/token";

    /// <summary>
    /// Computed service root used as the <see cref="HttpClient.BaseAddress"/>.
    /// </summary>
    /// <example>https://org.crm.dynamics.com/api/data/v9.2/</example>
    public string ServiceRoot => $"{ResourceUrl.TrimEnd('/')}/api/data/{ApiVersion}/";

    /// <summary>
    /// Validates that required fields are set based on the selected
    /// <see cref="AuthMethod"/>. Called automatically during
    /// <see cref="UseDataverseExtensions.UseDataverse"/>.
    /// </summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ResourceUrl))
            throw new InvalidOperationException("ResourceUrl is required.");

        switch (AuthMethod)
        {
            case DataverseAuthMethod.ClientSecret:
                if (string.IsNullOrWhiteSpace(ClientId)
                    || string.IsNullOrWhiteSpace(ClientSecret)
                    || string.IsNullOrWhiteSpace(TenantId))
                    throw new InvalidOperationException(
                        "ClientId, ClientSecret, and TenantId are required for ClientSecret authentication.");
                break;

            case DataverseAuthMethod.Certificate:
                if (string.IsNullOrWhiteSpace(ClientId)
                    || string.IsNullOrWhiteSpace(TenantId)
                    || string.IsNullOrWhiteSpace(CertificateThumbprint))
                    throw new InvalidOperationException(
                        "ClientId, TenantId, and CertificateThumbprint are required for Certificate authentication.");
                break;

            case DataverseAuthMethod.DefaultAzureCredential:
                // Only ResourceUrl is required — no other fields mandatory.
                break;

            default:
                throw new NotSupportedException($"Auth method {AuthMethod} is not supported.");
        }
    }
}

/// <summary>
/// Configures automatic retry behavior for transient HTTP failures.
/// </summary>
/// <remarks>
/// <para>
/// Two categories of failures are retried:
/// </para>
/// <list type="bullet">
/// <item><b>429 (Too Many Requests)</b> — uses the <c>Retry-After</c> response header if present,
/// otherwise falls back to exponential backoff starting from <see cref="BaseDelay"/>.</item>
/// <item><b>5xx (Server Error)</b> — exponential backoff: <c>BaseDelay * 2^attempt</c>.</item>
/// </list>
/// </remarks>
public class DataverseRetryOptions
{
    /// <summary>
    /// Maximum number of retry attempts after the initial request.
    /// Defaults to 3 (up to 4 total attempts including the first).
    /// </summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>
    /// Starting delay for exponential backoff. Defaults to 2 seconds.
    /// On attempt <c>N</c>, the delay is <c>BaseDelay * 2^N</c>:
    /// 2s → 4s → 8s → ...
    /// </summary>
    public TimeSpan BaseDelay { get; set; } = TimeSpan.FromSeconds(2);
}
