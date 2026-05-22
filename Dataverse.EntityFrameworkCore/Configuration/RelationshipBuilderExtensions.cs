using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dataverse.EntityFrameworkCore.Configuration;

public static class RelationshipBuilderExtensions
{
    /// <summary>
    /// Configures a foreign key lookup to a Dataverse entity that is NOT part of the EF Core model.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Typical Dataverse entities have lookup columns for system entities like
    /// BusinessUnit (<c>_businessunitid_value</c>), Owner (<c>_ownerid_value</c>),
    /// or custom entities you don't want to model. This method configures the FK
    /// column name and OData bind information in one call.
    /// </para>
    /// <para>
    /// The column name is derived automatically as <c>_&lt;propName&gt;value</c>
    /// (lowercase). The OData bind property name is the camelCase property name.
    /// </para>
    /// <para>
    /// Example:
    /// <code>
    /// entity.HasDataverseLookup(e => e.BusinessUnitId, "businessunits");
    /// </code>
    /// This configures:
    /// <list type="bullet">
    /// <item>Column: <c>_businessunitidvalue</c></item>
    /// <item>OData bind: <c>"businessunitid@odata.bind"</c></item>
    /// <item>Target entity set: <c>"businessunits"</c></item>
    /// </list>
    /// </para>
    /// </remarks>
    /// <typeparam name="TEntity">The entity type.</typeparam>
    /// <typeparam name="TProperty">The FK property type.</typeparam>
    /// <param name="entity">The entity type builder.</param>
    /// <param name="propertyExpression">Expression selecting the FK property.</param>
    /// <param name="entitySet">The Dataverse entity set name of the target (e.g. <c>"businessunits"</c>).</param>
    public static EntityTypeBuilder<TEntity> HasDataverseLookup<TEntity, TProperty>(
        this EntityTypeBuilder<TEntity> entity,
        Expression<Func<TEntity, TProperty>> propertyExpression,
        string entitySet)
        where TEntity : class
    {
        var memberExpression = (propertyExpression.Body as MemberExpression)
            ?? (MemberExpression)((UnaryExpression)propertyExpression.Body).Operand;
        var propName = memberExpression.Member.Name;

        var columnName = $"_{propName.ToLowerInvariant()}value";
        var bindName = propName[..1].ToLowerInvariant() + propName[1..];

        entity.Property(propName).HasColumnName(columnName);
        entity.Property(propName).Metadata.AddAnnotation("ODataBindPropertyName", bindName);
        entity.Property(propName).Metadata.AddAnnotation("ForeignEntitySet", entitySet);
        return entity;
    }

    /// <summary>
    /// Configures a many-to-many relationship through a Dataverse intersect table
    /// using the standard N:N pattern (join entity with two FK lookups).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Dataverse many-to-many relationships use an automatic intersect entity with
    /// two lookup columns. This method infers the FK column names from the entity
    /// type names:
    /// </para>
    /// <list type="bullet">
    /// <item>Left FK: <c>{LeftEntityName}id</c> (lowercase).</item>
    /// <item>Right FK: <c>{RightEntityName}id</c> (lowercase).</item>
    /// </list>
    /// <para>
    /// The join entity is annotated with <see cref="ManyToManyEntityData"/> so the
    /// write layer can resolve the N:N relationship when building OData $batch requests.
    /// </para>
    /// </remarks>
    public static EntityTypeBuilder UsingDataverseRelationship<TRelatedEntity, TEntity>(
        this CollectionCollectionBuilder<TRelatedEntity, TEntity> collectionCollectionBuilder,
        string joinTable)
        where TRelatedEntity : class
        where TEntity : class
    {
        var leftEntityName = typeof(TEntity).Name;
        var rightEntityName = typeof(TRelatedEntity).Name;
        var leftKey = $"{leftEntityName.ToLowerInvariant()}id";
        var rightKey = $"{rightEntityName.ToLowerInvariant()}id";
        var navigation = joinTable;

        var entityTypeBuilder = collectionCollectionBuilder.UsingEntity(joinTable,
            right => right.HasOne(typeof(TRelatedEntity)).WithMany().HasForeignKey(rightKey),
            left => left.HasOne(typeof(TEntity)).WithMany().HasForeignKey(leftKey));

        entityTypeBuilder.Metadata.AddAnnotation("ManyToManyEntityData", new ManyToManyEntityData
        {
            LeftEntityType = typeof(TEntity),
            LeftForeignKey = leftKey,
            RightEntityType = typeof(TRelatedEntity),
            RightForeignKey = rightKey,
            NavigationFromLeft = navigation
        });
        return entityTypeBuilder;
    }

    /// <summary>
    /// Metadata for a Dataverse many-to-many intersect entity, stored as an annotation
    /// on the join entity type and consumed by the OData batch write layer.
    /// </summary>
    internal class ManyToManyEntityData
    {
        public required Type LeftEntityType { get; init; }
        public required string LeftForeignKey { get; init; }
        public required Type RightEntityType { get; init; }
        public required string RightForeignKey { get; init; }
        public required string NavigationFromLeft { get; init; }
    }

    /// <summary>
    /// Returns <c>true</c> if this entity type is a join entity created by
    /// <see cref="UsingDataverseRelationship{TRelatedEntity, TEntity}"/>.
    /// </summary>
    internal static bool IsManyToManyJoinEntity(this IReadOnlyEntityType entityType)
        => entityType.FindAnnotation("ManyToManyEntityData") != null;

    /// <summary>
    /// Returns the many-to-many metadata for this join entity, or <c>null</c> if it is not one.
    /// </summary>
    internal static ManyToManyEntityData? GetManyToManyEntityData(this IReadOnlyEntityType entityType)
        => entityType.FindAnnotation("ManyToManyEntityData")?.Value as ManyToManyEntityData;
}
