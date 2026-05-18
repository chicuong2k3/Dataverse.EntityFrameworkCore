using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dataverse.EntityFrameworkCore.Configuration.Conventions;

/// <summary>
/// Orchestrates all Dataverse conventions and applies them to the EF Core model
/// after entity types are discovered.
/// </summary>
/// <remarks>
/// <para>
/// Conventions run after <c>OnModelCreating</c> completes. They automate
/// common Dataverse mappings so explicit fluent configuration is only needed
/// for deviations from the conventions.
/// </para>
/// <para>
/// Each convention implements <see cref="IDataverseConvention"/> and receives
/// each <see cref="IEntityType"/> in turn. Conventions modify the model
/// through the <see cref="ModelBuilder"/> API (e.g. setting column names,
/// marking read-only fields, configuring primary key generation).
/// </para>
/// </remarks>
internal class DataverseConventionSet
{
    private readonly List<IDataverseConvention> _conventions;

    public DataverseConventionSet()
    {
        _conventions = new List<IDataverseConvention>
        {
            new ColumnNamingConvention(),
            new PrimaryKeyConvention(),
            new ReadOnlyFieldsConvention(),
            new LookupConvention()
        };
    }

    public void Apply(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var convention in _conventions)
            {
                convention.Apply(entityType, modelBuilder);
            }
        }
    }
}

/// <summary>
/// A convention that transforms or annotates a single entity type during model building.
/// </summary>
internal interface IDataverseConvention
{
    void Apply(IMutableEntityType entityType, ModelBuilder modelBuilder);
}
