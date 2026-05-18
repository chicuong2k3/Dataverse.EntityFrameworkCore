using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dataverse.EntityFrameworkCore.Configuration.Conventions;

/// <summary>
/// Auto-detects foreign key relationships and stamps lookup column names
/// and OData bind property names based on the navigation property name.
/// </summary>
/// <remarks>
/// <para>
/// In Dataverse, foreign key columns follow the naming pattern
/// <c>_&lt;navprop&gt;value</c> (e.g. <c>_ownervalue</c>).
/// OData bind references use the navigation property name camelCased
/// (e.g. <c>"ownerid@odata.bind"</c>).
/// </para>
/// <para>
/// This convention only applies to single-column foreign keys with
/// a known dependent-to-principal navigation.
/// </para>
/// </remarks>
internal class LookupConvention : IDataverseConvention
{
    public void Apply(IMutableEntityType entityType, ModelBuilder modelBuilder)
    {
        var entityBuilder = modelBuilder.Entity(entityType.ClrType);
        foreach (var fk in entityType.GetForeignKeys())
        {
            if (fk.Properties.Count == 1)
            {
                var fkProp = fk.Properties[0];
                var navProp = fk.DependentToPrincipal?.Name;
                if (navProp is not null)
                {
                    // Column: _<navprop>value (e.g. _ownervalue)
                    var columnName = $"_{ColumnNamingConvention.ToLowercase(navProp)}value";
                    entityBuilder.Property(fkProp.Name).HasColumnName(columnName);

                    // OData bind: <navprop> (lowercase first char)
                    var bindName = ColumnNamingConvention.ToLowercase(navProp);
                    entityBuilder.Property(fkProp.Name).Metadata.AddAnnotation("ODataBindPropertyName", bindName);
                }
            }
        }
    }
}
