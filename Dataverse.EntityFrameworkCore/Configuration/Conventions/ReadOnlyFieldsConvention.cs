using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dataverse.EntityFrameworkCore.Configuration.Conventions;

/// <summary>
/// Marks well-known Dataverse system columns as read-only so EF Core
/// excludes them from insert and update operations.
/// </summary>
/// <remarks>
/// <para>
/// These columns are managed by the Dataverse platform and cannot be
/// written to by client code:
/// </para>
/// <list type="bullet">
/// <item><c>createdon</c> / <c>modifiedon</c> — audit timestamps.</item>
/// <item><c>createdby</c> / <c>modifiedby</c> — audit user references.</item>
/// <item><c>owningbusinessunit</c> / <c>ownerid</c> / <c>owninguser</c> — ownership.</item>
/// <item><c>versionnumber</c> — optimistic concurrency token incremented by Dataverse.</item>
/// </list>
/// <para>
/// The <c>"IsDataverseReadOnly"</c> annotation is consumed by the write layer
/// (<see cref="Save.Serialization.JsonEntitySerializer"/>) to skip these
/// properties when building OData JSON bodies.
/// </para>
/// </remarks>
internal class ReadOnlyFieldsConvention : IDataverseConvention
{
    private static readonly HashSet<string> ReadOnlyColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "createdon", "modifiedon", "createdby", "modifiedby",
        "owningbusinessunit", "ownerid", "owninguser", "versionnumber"
    };

    public void Apply(IMutableEntityType entityType, ModelBuilder modelBuilder)
    {
        var entityBuilder = modelBuilder.Entity(entityType.ClrType);
        foreach (var property in entityType.GetProperties())
        {
            var columnName = property.GetColumnName();
            if (ReadOnlyColumns.Contains(columnName))
            {
                entityBuilder.Property(property.Name).Metadata.AddAnnotation("IsDataverseReadOnly", true);
            }
        }
    }
}
