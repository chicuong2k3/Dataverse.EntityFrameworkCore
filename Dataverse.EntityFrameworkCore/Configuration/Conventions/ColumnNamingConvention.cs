using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dataverse.EntityFrameworkCore.Configuration.Conventions;

/// <summary>
/// Converts PascalCase .NET property names to camelCase Dataverse column names.
/// </summary>
/// <remarks>
/// <para>
/// In Dataverse, logical attribute names are always lowercase.
/// This convention automatically maps <c>AccountName</c> → <c>accountName</c>
/// and <c>Id</c> → <c>id</c>, so you only need explicit <c>HasColumnName</c>
/// when the Dataverse name diverges from camelCase.
/// </para>
/// <para>
/// Properties that already have an explicit <c>HasColumnName</c> configured
/// are left unchanged.
/// </para>
/// </remarks>
internal class ColumnNamingConvention : IDataverseConvention
{
    public void Apply(IMutableEntityType entityType, ModelBuilder modelBuilder)
    {
        var entityBuilder = modelBuilder.Entity(entityType.ClrType);
        foreach (var property in entityType.GetProperties())
        {
            if (property.PropertyInfo is null) continue;
            if (property.GetColumnName() == property.Name) // Not explicitly set
            {
                var columnName = ToLowercase(property.Name);
                entityBuilder.Property(property.Name).HasColumnName(columnName);
            }
        }
    }

    /// <summary>
    /// Lowercases the first character of the given name.
    /// <c>"AccountName"</c> → <c>"accountName"</c>, <c>"Id"</c> → <c>"id"</c>.
    /// </summary>
    internal static string ToLowercase(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        return char.ToLowerInvariant(name[0]) + name[1..];
    }
}
