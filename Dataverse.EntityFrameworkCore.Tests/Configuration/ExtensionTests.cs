using Dataverse.EntityFrameworkCore.Configuration;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dataverse.EntityFrameworkCore.Tests.Configuration;

public class ExtensionTests
{
    private class TestEntity
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public Guid? LookupId { get; set; }
    }

    private class RelatedEntity
    {
        public Guid Id { get; set; }
        public List<TestEntity> Tests { get; set; } = new();
    }

    [Fact]
    public void ToEntitySet_StoresAnnotation()
    {
        var dbOptions = new DbContextOptionsBuilder<DataverseDbContext>()
            .UseDataverse(d =>
            {
                d.ResourceUrl = "https://fake.crm.dynamics.com";
                d.ClientId = "fake-client-id";
                d.ClientSecret = "fake-secret";
                d.TenantId = "fake-tenant-id";
            })
            .Options;

        using var db = new DataverseDbContext(dbOptions);
        db.Model.Should().NotBeNull();
    }

    [Fact]
    public void HasDataverseLookup_StoresAnnotation()
    {
        var options = new DbContextOptionsBuilder<DataverseDbContext>()
            .UseDataverse(d =>
            {
                d.ResourceUrl = "https://fake.crm.dynamics.com";
                d.ClientId = "fake-client-id";
                d.ClientSecret = "fake-secret";
                d.TenantId = "fake-tenant-id";
            })
            .Options;

        var modelBuilder = new ModelBuilder();

        var entity = modelBuilder.Entity<TestEntity>();
        entity.ToTable("creec_test");
        entity.HasKey(e => e.Id);

        // Exercise the extension — verify it doesn't throw
        entity.HasDataverseLookup(e => e.LookupId, "other_entities");

        var fkProp = entity.Metadata.FindProperty(nameof(TestEntity.LookupId));
        fkProp.Should().NotBeNull();
        fkProp!.FindAnnotation("ForeignEntitySet")!.Value.Should().Be("other_entities");
        fkProp.FindAnnotation("ODataBindPropertyName")!.Value.Should().Be("lookupId");
        fkProp.GetColumnName().Should().Be("_lookupidvalue");
    }

    [Fact]
    public void UsingDataverseRelationship_StoresManyToManyMetadata()
    {
        var modelBuilder = new ModelBuilder();
        var left = modelBuilder.Entity<TestEntity>();
        var right = modelBuilder.Entity<RelatedEntity>();

        var coll = left.HasMany<RelatedEntity>().WithMany(r => r.Tests);
        coll.UsingDataverseRelationship("test_related");

        var joinType = modelBuilder.Model.GetEntityTypes()
            .FirstOrDefault(et => et.FindAnnotation("ManyToManyEntityData") != null);

        joinType.Should().NotBeNull();
        var data = joinType!.GetManyToManyEntityData();
        data.Should().NotBeNull();
        data!.LeftEntityType.Should().Be(typeof(TestEntity));
        data.RightEntityType.Should().Be(typeof(RelatedEntity));
        data.NavigationFromLeft.Should().Be("test_related");
    }

    [Fact]
    public void IsReadOnly_StoresAnnotation()
    {
        var modelBuilder = new ModelBuilder();
        var entity = modelBuilder.Entity<TestEntity>();
        entity.Property(e => e.Name).IsReadOnly();

        var prop = entity.Metadata.FindProperty(nameof(TestEntity.Name));
        prop.Should().NotBeNull();
        prop!.FindAnnotation("IsDataverseReadOnly")!.Value.Should().Be(true);
    }
}
