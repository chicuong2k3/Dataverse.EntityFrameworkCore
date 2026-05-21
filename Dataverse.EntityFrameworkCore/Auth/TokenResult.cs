namespace Dataverse.EntityFrameworkCore.Auth;

public record TokenResult(string AccessToken, DateTimeOffset ExpiresOn);
