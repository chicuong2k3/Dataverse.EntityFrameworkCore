namespace Dataverse.EntityFrameworkCore;

public enum DataverseAuthMethod
{
    ClientSecret,
    Certificate,
    DefaultAzureCredential
}

public class DataverseConnectionOptions
{
    public string ResourceUrl { get; set; } = string.Empty;
    public string ApiVersion { get; set; } = "v9.2";
    public DataverseAuthMethod AuthMethod { get; set; } = DataverseAuthMethod.ClientSecret;
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public string? TenantId { get; set; }
    public string? CertificateThumbprint { get; set; }
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
    public DataverseRetryOptions RetryOptions { get; set; } = new();

    public string Authority => $"https://login.microsoftonline.com/{TenantId}/oauth2/v2.0/token";
    public string ServiceRoot => $"{ResourceUrl.TrimEnd('/')}/api/data/{ApiVersion}/";

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ResourceUrl))
            throw new InvalidOperationException("ResourceUrl is required.");
        if (AuthMethod == DataverseAuthMethod.ClientSecret)
        {
            if (string.IsNullOrWhiteSpace(ClientId) || string.IsNullOrWhiteSpace(ClientSecret) || string.IsNullOrWhiteSpace(TenantId))
                throw new InvalidOperationException("ClientId, ClientSecret, and TenantId are required for ClientSecret authentication.");
        }
    }
}

public class DataverseRetryOptions
{
    public int MaxRetries { get; set; } = 3;
    public TimeSpan BaseDelay { get; set; } = TimeSpan.FromSeconds(2);
}
