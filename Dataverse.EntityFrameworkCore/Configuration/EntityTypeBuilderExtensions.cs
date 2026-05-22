using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dataverse.EntityFrameworkCore.Configuration;

public static class EntityTypeBuilderExtensions
{
    /// <summary>
    /// Specifies the Dataverse entity set name (table name in OData URLs) for this entity type.
    /// </summary>
    /// <remarks>
    /// <para>
    /// In Dataverse, the entity set name is the plural name used in Web API URLs
    /// (e.g. <c>accounts</c>, <c>contacts</c>, <c>creec_things</c>).
    /// If not set via this method, the entity set name is inferred by
    /// pluralizing <see cref="EntityTypeBuilder.ToTable"/> (adding <c>"s"</c>).
    /// </para>
    /// <para>
    /// Use this when the simple pluralization rule doesn't match your Dataverse
    /// schema — for example, when the entity set has a custom prefix or an
    /// irregular plural form.
    /// </para>
    /// </remarks>
    /// <param name="entityType">The entity type builder.</param>
    /// <param name="value">The Dataverse entity set logical name (plural).</param>
    public static void ToEntitySet(this EntityTypeBuilder entityType, string value)
        => entityType.Metadata.AddAnnotation("entitySetName", value);

    /// <summary>
    /// Resolves the Dataverse entity set name for the given entity type.
    /// </summary>
    /// <returns>
    /// The value from <see cref="ToEntitySet"/> if set, otherwise the table name
    /// pluralized by appending <c>"s"</c> (unless the name already ends in <c>s</c>).
    /// </returns>
    internal static string GetEntitySetName(this IReadOnlyEntityType entityType)
    {
        var entitySetName = entityType.FindAnnotation("entitySetName")?.Value?.ToString();
        if (entitySetName is not null) return entitySetName;

        var tableName = entityType.GetTableName()
            ?? throw new InvalidOperationException($"Table name not found for {entityType.Name}. Use ToTable() or ToEntitySet().");

        return tableName.EndsWith('s') ? tableName : tableName + "s";
    }
}
