using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dataverse.EntityFrameworkCore.Configuration.Conventions;

/// <summary>
/// Configures GUID primary keys for automatic value generation.
/// </summary>
/// <remarks>
/// <para>
/// Dataverse generates GUID primary keys server-side. This convention marks
/// single-column GUID primary keys as <c>ValueGeneratedOnAdd</c> so EF Core
/// does not attempt to send a key value on insert — Dataverse assigns it.
/// </para>
/// <para>
/// The primary key column name must match the camelCase convention (i.e. a
/// property named <c>Id</c> must have a column name of <c>id</c>) for the
/// convention to apply. This avoids accidentally configuring primary keys
/// that have explicit column name overrides.
/// </para>
/// </remarks>
internal class PrimaryKeyConvention : IDataverseConvention
{
    public void Apply(IMutableEntityType entityType, ModelBuilder modelBuilder)
    {
        var entityBuilder = modelBuilder.Entity(entityType.ClrType);
        var pk = entityType.FindPrimaryKey();
        if (pk is not null && pk.Properties.Count == 1)
        {
            var pkProp = pk.Properties[0];
            if (pkProp.ClrType == typeof(Guid) && pkProp.GetColumnName() == ColumnNamingConvention.ToLowercase(pkProp.Name))
            {
                entityBuilder.Property(pkProp.Name).ValueGeneratedOnAdd();
            }
        }
    }
}
