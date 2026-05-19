using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Dataverse.EntityFrameworkCore.Save;
using Dataverse.EntityFrameworkCore.Save.Batch;

namespace Dataverse.EntityFrameworkCore;

public class DataverseDbContext(DbContextOptions options) : DbContext(options)
{
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var writeProvider = new ODataWriteProvider();
        return await writeProvider.SaveChangesAsync(this, cancellationToken);
    }

    internal string GetBatchCommandForAssertion()
    {
        using var httpClient = CreateHttpClient();
        var builder = new BatchContentBuilder();
        return builder.Build(Guid.Empty, httpClient.BaseAddress?.ToString() ?? "", ChangeTracker, Model, () => Guid.Empty) ?? "";
    }

    public HttpClient CreateHttpClient()
    {
        var factory = this.GetService<IHttpClientFactory>();
        var connectOptions = this.GetService<DataverseConnectionOptions>();
        return factory.CreateClient(connectOptions.ResourceUrl);
    }
}
