using System.Linq.Expressions;
using Dataverse.EntityFrameworkCore.Query.FetchXml;
using Dataverse.EntityFrameworkCore.Query.Materialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dataverse.EntityFrameworkCore.Tests.Query;

public class FetchXmlBuilderTests
{
    private class TestEntity
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public int Status { get; set; }
    }

    private class ConfiguredEntity
    {
        public Guid Id { get; set; }
        public string DisplayName { get; set; } = "";
    }

    private class TestModelContext : DbContext
    {
        public DbSet<TestEntity> Tests => Set<TestEntity>();
        public DbSet<ConfiguredEntity> Configs => Set<ConfiguredEntity>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseInMemoryDatabase(Guid.NewGuid().ToString());
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TestEntity>(e => e.ToTable("tests"));
            modelBuilder.Entity<ConfiguredEntity>(e => e.ToTable("cfgs"));
        }
    }

    private class ParentEntity
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public List<ChildEntity> Children { get; set; } = new();
    }

    private class ChildEntity
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = "";
        public Guid ParentId { get; set; }
        public ParentEntity? Parent { get; set; }
    }

    private class Grandparent
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public List<ParentEntity> Parents { get; set; } = new();
    }

    private class ParentChildTestContext : DbContext
    {
        public DbSet<ParentEntity> Parents => Set<ParentEntity>();
        public DbSet<ChildEntity> Children => Set<ChildEntity>();
        public DbSet<Grandparent> Grandparents => Set<Grandparent>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseInMemoryDatabase(Guid.NewGuid().ToString());
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ParentEntity>(e =>
            {
                e.ToTable("parents");
                e.HasKey(x => x.Id);
                e.HasMany(x => x.Children).WithOne(x => x.Parent).HasForeignKey(x => x.ParentId);
            });
            modelBuilder.Entity<ChildEntity>(e =>
            {
                e.ToTable("children");
                e.HasKey(x => x.Id);
            });
            modelBuilder.Entity<Grandparent>(e =>
            {
                e.ToTable("grandparents");
                e.HasKey(x => x.Id);
                e.HasMany(x => x.Parents).WithOne().HasForeignKey(x => x.Id);
            });
        }
    }

    private static (IModel Model, string EntitySet) BuildTestModel()
    {
        using var db = new TestModelContext();
        return (db.Model, "tests");
    }

    private static (IModel Model, string EntitySet) BuildConfiguredModel(
        Action<EntityTypeBuilder<ConfiguredEntity>>? configure = null)
    {
        using var db = new TestModelContext();
        if (configure is not null)
        {
            // Rebuild model with custom config by creating a dedicated context
            return BuildConfiguredModelInternal(configure);
        }
        return (db.Model, "cfgs");
    }

    private static (IModel Model, string EntitySet) BuildConfiguredModelInternal(
        Action<EntityTypeBuilder<ConfiguredEntity>> configure)
    {
        var options = new DbContextOptionsBuilder<DataverseDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new DataverseDbContext(options);
        var mb = new ModelBuilder();
        var entity = mb.Entity<ConfiguredEntity>();
        entity.ToTable("cfgs");
        entity.Property(e => e.Id);
        entity.Property(e => e.DisplayName);
        configure(entity);
        var model = mb.FinalizeModel();
        return (model, "cfgs");
    }

    [Fact]
    public void BuildFromExpression_EqualityFilter_GeneratesCondition()
    {
        Expression<Func<TestEntity, bool>> predicate = e => e.Name == "Contoso";
        var (model, entitySet) = BuildTestModel();

        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromExpression(predicate, entitySet, model);

        xml.Should().Contain("<fetch mapping='logical'>");
        xml.Should().Contain("<entity name='tests'>");
        xml.Should().Contain("<filter>");
        xml.Should().Contain("operator='eq'");
        xml.Should().Contain("value='Contoso'");
    }

    [Fact]
    public void BuildFromExpression_GreaterThan_GeneratesCondition()
    {
        Expression<Func<TestEntity, bool>> predicate = e => e.Status > 10;

        var (model, entitySet) = BuildTestModel();
        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromExpression(predicate, entitySet, model);

        xml.Should().Contain("operator='gt'");
        xml.Should().Contain("value='10'");
    }

    [Fact]
    public void BuildFromExpression_LessThanOrEqual_GeneratesCondition()
    {
        Expression<Func<TestEntity, bool>> predicate = e => e.Status <= 5;

        var (model, entitySet) = BuildTestModel();
        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromExpression(predicate, entitySet, model);

        xml.Should().Contain("operator='le'");
        xml.Should().Contain("value='5'");
    }

    [Fact]
    public void BuildFromExpression_Contains_GeneratesLikeFilter()
    {
        Expression<Func<TestEntity, bool>> predicate = e => e.Name.Contains("Contoso");

        var (model, entitySet) = BuildTestModel();
        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromExpression(predicate, entitySet, model);

        xml.Should().Contain("operator='like'");
        xml.Should().Contain("value='%Contoso%'");
    }

    [Fact]
    public void BuildFromExpression_AndAlso_GeneratesMultipleConditions()
    {
        Expression<Func<TestEntity, bool>> predicate = e => e.Name == "Contoso" && e.Status > 10;

        var (model, entitySet) = BuildTestModel();
        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromExpression(predicate, entitySet, model);

        xml.Should().Contain("operator='eq'");
        xml.Should().Contain("value='Contoso'");
        xml.Should().Contain("operator='gt'");
        xml.Should().Contain("value='10'");
    }

    [Fact]
    public void BuildFromExpression_NoFilter_GeneratesValidXml()
    {
        Expression<Func<TestEntity, bool>> predicate = e => true;

        var (model, entitySet) = BuildTestModel();
        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromExpression(predicate, entitySet, model);

        xml.Should().Contain("<fetch mapping='logical'>");
        xml.Should().Contain("<entity name='tests'>");
        xml.Should().NotContain("<filter>");
    }

    [Fact]
    public void BuildFromExpression_IncludesAttributes()
    {
        Expression<Func<TestEntity, bool>> predicate = e => e.Name == "Contoso";

        var (model, entitySet) = BuildTestModel();
        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromExpression(predicate, entitySet, model);

        xml.Should().Contain("<attribute name='Id' />");
        xml.Should().Contain("<attribute name='Name' />");
        xml.Should().Contain("<attribute name='Status' />");
    }

    [Fact]
    public void BuildFromExpression_UsesCustomColumnName()
    {
        Expression<Func<ConfiguredEntity, bool>> predicate = e => e.DisplayName == "Test";

        var (model, entitySet) = BuildConfiguredModelInternal(e =>
        {
            e.Property(x => x.DisplayName).HasColumnName("new_displayname");
        });

        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromExpression(predicate, entitySet, model);

        xml.Should().Contain("<attribute name='Id' />");
        xml.Should().Contain("<attribute name='new_displayname' />");
        xml.Should().Contain("attribute='new_displayname'");
    }

    [Fact]
    public void BuildFromExpression_EntityNotInModel_Throws()
    {
        Expression<Func<TestEntity, bool>> predicate = e => e.Name == "Contoso";

        var options = new DbContextOptionsBuilder<DataverseDbContext>()
            .UseInMemoryDatabase("empty_db")
            .Options;
        using var db = new DataverseDbContext(options);

        var builder = new FetchXmlBuilder();
        var act = () => builder.BuildFromExpression(predicate, "tests", db.Model);

        act.Should().Throw<InvalidOperationException>().WithMessage("*not in model*");
    }

    [Fact]
    public void BuildFromQueryable_WhereAndOrderBy_GeneratesFetchXml()
    {
        var (model, entitySet) = BuildTestModel();

        var query = new List<TestEntity>().AsQueryable()
            .Where(e => e.Name == "Contoso")
            .OrderBy(e => e.Status);

        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromQueryable(query, entitySet, model);

        xml.Should().Contain("<fetch mapping='logical'>");
        xml.Should().Contain("<entity name='tests'>");
        xml.Should().Contain("<filter type='and'>");
        xml.Should().Contain("operator='eq'");
        xml.Should().Contain("<order attribute='Status' descending='false' />");
    }

    [Fact]
    public void BuildFromQueryable_OrderByDescending_GeneratesDescendingOrder()
    {
        var (model, entitySet) = BuildTestModel();
        var query = new List<TestEntity>().AsQueryable()
            .OrderByDescending(e => e.Status);

        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromQueryable(query, entitySet, model);

        xml.Should().Contain("<order attribute='Status' descending='true' />");
    }

    [Fact]
    public void BuildFromQueryable_NoConditions_GeneratesBasicXml()
    {
        var (model, entitySet) = BuildTestModel();
        var query = new List<TestEntity>().AsQueryable();

        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromQueryable(query, entitySet, model);

        xml.Should().Contain("<fetch mapping='logical'>");
        xml.Should().Contain("<entity name='tests'>");
        xml.Should().NotContain("<filter");
        xml.Should().NotContain("<order");
    }

    [Fact]
    public void FetchXmlBuilder_GeneratedXml_ClosesAllTags()
    {
        Expression<Func<TestEntity, bool>> predicate = e => e.Name == "Contoso";

        var (model, entitySet) = BuildTestModel();
        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromExpression(predicate, entitySet, model);

        xml.Should().EndWith("</fetch>" + Environment.NewLine);
        xml.Should().Contain("</entity>");
        xml.Should().Contain("</filter>");
    }

    [Fact]
    public void BuildFromQueryable_WithInclude_GeneratesLinkEntity()
    {
        using var db = new ParentChildTestContext();
        var query = db.Parents.Include(e => e.Children);

        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromQueryable(query, "parents", db.Model);

        xml.Should().Contain("<link-entity");
        xml.Should().Contain("alias='children'");
    }

    [Fact]
    public void BuildFromQueryable_WithThenInclude_GeneratesNestedLinkEntity()
    {
        using var db = new ParentChildTestContext();
        var query = db.Grandparents.Include(e => e.Parents).ThenInclude(p => p.Children);

        var builder = new FetchXmlBuilder();
        var xml = builder.BuildFromQueryable(query, "grandparents", db.Model);

        xml.Should().Contain("<link-entity");
        var linkCount = xml.Split("<link-entity").Length - 1;
        linkCount.Should().Be(2, "ThenInclude should generate a nested link-entity");
    }

    [Fact]
    public void ParseAggregateResult_ParsesCount()
    {
        var xml = @"<resultset mapping='logical'><result><count>42</count></result></resultset>";
        var result = EntityMaterializer.ParseAggregateResult<int>(xml, "count");
        result.Should().Be(42);
    }
}
