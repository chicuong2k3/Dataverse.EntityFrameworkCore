namespace Dataverse.EntityFrameworkCore.Types;

/// <summary>
/// Represents a reference to another Dataverse entity (lookup / foreign key).
/// </summary>
/// <remarks>
/// <para>
/// In Dataverse, lookups are represented as GUIDs with an optional logical name
/// identifying the target entity type. Use this type for properties that reference
/// entities outside your EF Core model (e.g. a <c>CreatedBy</c> or <c>OwningUser</c> field
/// where the target table is not modeled).
/// </para>
/// <para>
/// The built-in <see cref="Converters.EntityReferenceConverter"/> handles conversion
/// between <see cref="EntityReference"/> and the GUID sent in OData JSON bind references
/// / received in Fetch XML results.
/// </para>
/// </remarks>
public class EntityReference
{
    /// <summary>
    /// The GUID primary key of the referenced entity.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The logical name of the referenced entity type (e.g. <c>"systemuser"</c>, <c>"businessunit"</c>).
    /// Returns the entity set name without the <c>creec_</c> prefix.
    /// </summary>
    public string? LogicalName { get; set; }

    public EntityReference() { }

    public EntityReference(Guid id, string? logicalName = null)
    {
        Id = id;
        LogicalName = logicalName;
    }

    /// <summary>
    /// Returns a debug-friendly representation: <c>LogicalName(Id)</c>.
    /// </summary>
    public override string ToString() => $"{LogicalName}({Id})";
}
