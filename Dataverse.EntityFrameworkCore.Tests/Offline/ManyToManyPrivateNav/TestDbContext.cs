namespace Dataverse.EntityFrameworkCore.Tests.Offline.ManyToManyPrivateNav;
internal class TestDbContext(DbContextOptions<TestDbContext> options) : DataverseDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new AccountConfiguration());
        modelBuilder.ApplyConfiguration(new CnaeRelConfiguration());
    }
}
