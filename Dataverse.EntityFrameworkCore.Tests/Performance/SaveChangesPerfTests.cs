using System.Diagnostics;

namespace Dataverse.EntityFrameworkCore.Tests.Performance;

[Trait("Category", "Performance")]
public class SaveChangesPerfTests
{
    private const string ResourceUrl = "https://your-org.crm.dynamics.com";
    private const string ClientId = "your-client-id";
    private const string ClientSecret = "your-client-secret";
    private const string TenantId = "your-tenant-id";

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
        return new DataverseDbContext(options);
    }

    [Fact]
    public async Task SaveChanges_SingleEntity_UnderOneSecond()
    {
        using var db = CreateContext();
        var sw = Stopwatch.StartNew();

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 1_000,
            $"Single entity save took {sw.ElapsedMilliseconds}ms, budget is 1000ms");
    }

    [Fact]
    public async Task SaveChanges_FiftyEntities_UnderFiveSeconds()
    {
        using var db = CreateContext();
        var sw = Stopwatch.StartNew();

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 5_000,
            $"50-entity save took {sw.ElapsedMilliseconds}ms, budget is 5000ms");
    }

    [Fact]
    public async Task SaveChanges_HundredEntities_UnderTenSeconds()
    {
        using var db = CreateContext();
        var sw = Stopwatch.StartNew();

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 10_000,
            $"100-entity save took {sw.ElapsedMilliseconds}ms, budget is 10000ms");
    }
}
