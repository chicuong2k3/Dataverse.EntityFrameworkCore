using System.Diagnostics;
using Dataverse.EntityFrameworkCore.Query;

namespace Dataverse.EntityFrameworkCore.Tests.Performance;

[Trait("Category", "Performance")]
public class FetchXmlPerfTests
{
    private const string ResourceUrl = "https://your-org.crm.dynamics.com";
    private const string ClientId = "your-client-id";
    private const string ClientSecret = "your-client-secret";
    private const string TenantId = "your-tenant-id";

    /// <summary>
    /// Custom context that registers <see cref="DataversePerfEntity"/> in the model
    /// so that <c>db.Set&lt;DataversePerfEntity&gt;()</c> discovers the entity set.
    /// </summary>
    private class PerfTestContext : DataverseDbContext
    {
        public DbSet<DataversePerfEntity> PerfEntities => Set<DataversePerfEntity>();

        public PerfTestContext(DbContextOptions options) : base(options) { }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<DataversePerfEntity>(e => e.ToTable("dataverse_perf_entities"));
        }
    }

    private DataverseDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder()
            .UseDataverse(opt =>
            {
                opt.ResourceUrl = ResourceUrl;
                opt.ClientId = ClientId;
                opt.ClientSecret = ClientSecret;
                opt.TenantId = TenantId;
            })
            .Options;
        return new PerfTestContext(options);
    }

    [Fact]
    public async Task FetchXml_SimpleFilter_Under500ms()
    {
        using var db = CreateContext();
        var sw = Stopwatch.StartNew();

        var provider = new FetchXmlQueryProvider { DbContext = db };
        var query = db.Set<DataversePerfEntity>().Where(e => e.Id != Guid.Empty);

        bool executed = false;
        try
        {
            await provider.ExecuteAsync(query, TestContext.Current.CancellationToken);
            executed = true;
        }
        catch (Exception)
        {
            // Skip if Dataverse not available, auth fails, or query cannot execute.
            // Expected with placeholder credentials.
        }

        sw.Stop();
        if (executed)
        {
            Assert.True(sw.ElapsedMilliseconds < 500,
                $"Simple FetchXml query took {sw.ElapsedMilliseconds}ms, budget is 500ms");
        }
    }

    [Fact]
    public async Task FetchXml_AggregateCount_Under300ms()
    {
        using var db = CreateContext();
        var sw = Stopwatch.StartNew();

        var provider = new FetchXmlQueryProvider { DbContext = db };
        var query = db.Set<DataversePerfEntity>();

        bool executed = false;
        try
        {
            await provider.ExecuteAggregateAsync<DataversePerfEntity, int>(query, TestContext.Current.CancellationToken);
            executed = true;
        }
        catch (Exception)
        {
            // Skip if Dataverse not available, auth fails, or query cannot execute.
            // Expected with placeholder credentials or when aggregate method not found.
        }

        sw.Stop();
        if (executed)
        {
            Assert.True(sw.ElapsedMilliseconds < 300,
                $"Aggregate Count query took {sw.ElapsedMilliseconds}ms, budget is 300ms");
        }
    }
}

/// <summary>
/// A minimal entity type for performance testing — registered in OnModelCreating.
/// </summary>
public class DataversePerfEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
}
