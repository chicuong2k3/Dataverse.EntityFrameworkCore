using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dataverse.EntityFrameworkCore.Configuration;

public static class PropertyBuilderExtensions
{
    /// <summary>
    /// Marks a property as read-only — it will be excluded from insert and update
    /// requests sent to Dataverse.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Use this for properties that map to Dataverse system columns like
    /// <c>createdon</c>, <c>modifiedon</c>, or custom fields managed by
    /// platform logic. The <see cref="Conventions.ReadOnlyFieldsConvention"/>
    /// automatically marks well-known system columns.
    /// </para>
    /// </remarks>
    public static PropertyBuilder<T> IsReadOnly<T>(this PropertyBuilder<T> property)
    {
        property.Metadata.AddAnnotation("IsDataverseReadOnly", true);
        return property;
    }

    /// <summary>
    /// Sets the OData bind property name used when constructing <c>@odata.bind</c>
    /// references for foreign key lookups.
    /// </summary>
    /// <remarks>
    /// <para>
    /// In Dataverse OData, relationships are expressed as <c>prop@odata.bind</c>
    /// rather than simple foreign key values. The bind property name is typically
    /// the navigation property name with the first letter lowercased
    /// (e.g. <c>"ownerid"</c> for an <c>OwnerId</c> property).
    /// </para>
    /// </remarks>
    /// <param name="property">The property builder.</param>
    /// <param name="value">The OData bind property name (e.g. <c>"ownerid"</c>).</param>
    public static PropertyBuilder<T> HasODataBindPropertyName<T>(this PropertyBuilder<T> property, string value)
    {
        property.Metadata.AddAnnotation("ODataBindPropertyName", value);
        return property;
    }

    // --- Internal helpers consumed by the write layer ---

    /// <summary>
    /// Returns <c>true</c> if the property has been annotated as Dataverse read-only.
    /// </summary>
    internal static bool IsDataverseReadOnly(this PropertyEntry property)
    {
        var value = property.Metadata.FindAnnotation("IsDataverseReadOnly")?.Value;
        return value is bool b && b;
    }

    /// <summary>
    /// Returns the OData bind property name if set, otherwise <c>null</c>.
    /// </summary>
    internal static string? GetODataBindPropertyName(this PropertyEntry property)
    {
        return property.Metadata.FindAnnotation("ODataBindPropertyName")?.Value?.ToString();
    }

    /// <summary>
    /// Returns the foreign entity set name for a property configured with
    /// <see cref="RelationshipBuilderExtensions.HasDataverseLookup{TEntity, TProperty}(EntityTypeBuilder{TEntity}, System.Linq.Expressions.Expression{System.Func{TEntity, TProperty}}, string)"/>.
    /// </summary>
    internal static string? GetForeignEntitySet(this PropertyEntry property)
    {
        return property.Metadata.FindAnnotation("ForeignEntitySet")?.Value?.ToString();
    }
}
