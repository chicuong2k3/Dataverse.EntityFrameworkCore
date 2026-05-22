using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using Dataverse.EntityFrameworkCore.Query.FetchXml;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dataverse.EntityFrameworkCore.Query.Materialization;

internal static class EntityMaterializer
{
    public static List<TEntity> Materialize<TEntity>(string fetchXmlResult, IModel model)
        where TEntity : class
    {
        var entityType = model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} not in model.");

        var doc = XDocument.Parse(fetchXmlResult);
        var results = new List<TEntity>();
        var constructor = typeof(TEntity).GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            Type.EmptyTypes)
            ?? throw new InvalidOperationException($"No parameterless constructor for {typeof(TEntity).Name}");

        foreach (var row in doc.Descendants("row"))
        {
            var entity = (TEntity)constructor.Invoke(null);
            foreach (var property in entityType.GetProperties())
            {
                if (property.PropertyInfo is null) continue;
                var columnName = property.GetColumnName();
                var attribute = row.Attribute(columnName);
                if (attribute is not null)
                {
                    var value = ConvertValue(attribute.Value, property);
                    property.PropertyInfo.SetValue(entity, value);
                }
            }
            results.Add(entity);
        }

        return results;
    }

    private static object? ConvertValue(string? value, IProperty property)
    {
        if (value is null) return null;

        var converter = property.GetValueConverter();
        if (converter is Types.IDataverseValueConverter dvConverter)
            return dvConverter.ConvertFromDataverseResult(value);

        var targetType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;

        if (targetType == typeof(Guid)) return Guid.Parse(value);
        if (targetType == typeof(int)) return int.Parse(value);
        if (targetType == typeof(long)) return long.Parse(value);
        if (targetType == typeof(decimal)) return decimal.Parse(value);
        if (targetType == typeof(double)) return double.Parse(value);
        if (targetType == typeof(bool)) return bool.Parse(value);
        if (targetType == typeof(DateTime)) return DateTime.Parse(value);
        if (targetType == typeof(DateOnly)) return DateOnly.Parse(value);

        return value;
    }

    public static List<TEntity> MaterializeWithIncludes<TEntity>(
        string fetchXmlResult,
        IModel model,
        IReadOnlyList<IncludeNode> includeNodes) where TEntity : class
    {
        var results = Materialize<TEntity>(fetchXmlResult, model);

        if (includeNodes.Count == 0) return results;

        var doc = XDocument.Parse(fetchXmlResult);
        var entityType = model.FindEntityType(typeof(TEntity))!;

        foreach (var row in doc.Descendants("row"))
        {
            var pkAttr = entityType.FindPrimaryKey()!.Properties[0];
            var pkColumn = pkAttr.GetColumnName();
            var pkValue = row.Attribute(pkColumn)?.Value;
            if (pkValue is null) continue;

            var parent = results.FirstOrDefault(e =>
            {
                var epk = entityType.FindPrimaryKey()!.Properties[0];
                var epkVal = epk.PropertyInfo!.GetValue(e);
                return epkVal?.ToString() == pkValue;
            });
            if (parent is null) continue;

            foreach (var node in includeNodes)
                HydrateNavigation(parent, row, node, model);
        }

        return results;
    }

    private static void HydrateNavigation(object parent, XElement row, IncludeNode node, IModel model)
    {
        var parentType = model.FindEntityType(parent.GetType());
        if (parentType is null) return;

        var navigation = parentType.FindNavigation(node.NavigationName);
        if (navigation is null) return;

        var aliasPrefix = node.Alias + ".";
        var hasData = row.Attributes().Any(a => a.Name.LocalName.StartsWith(aliasPrefix));
        if (!hasData) return;

        var childType = node.EntityType;
        var childConstructor = childType.GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            Type.EmptyTypes);
        if (childConstructor is null) return;

        var child = childConstructor.Invoke(null);
        var childEntityType = model.FindEntityType(childType);
        if (childEntityType is null) return;

        foreach (var prop in childEntityType.GetProperties())
        {
            if (prop.PropertyInfo is null) continue;
            var colName = prop.GetColumnName();
            var aliasedName = aliasPrefix + colName;
            var attr = row.Attribute(aliasedName);
            if (attr is not null)
            {
                var value = ConvertValue(attr.Value, prop);
                prop.PropertyInfo.SetValue(child, value);
            }
        }

        navigation.PropertyInfo?.SetValue(parent, node.IsCollection
            ? AddToCollection(parent, navigation, child)
            : child);

        foreach (var childNode in node.Children)
            HydrateNavigation(child, row, childNode, model);
    }

    private static object AddToCollection(object parent, INavigation navigation, object child)
    {
        var collection = navigation.PropertyInfo!.GetValue(parent);
        if (collection is null)
        {
            var listType = typeof(List<>).MakeGenericType(navigation.TargetEntityType.ClrType);
            collection = Activator.CreateInstance(listType);
            navigation.PropertyInfo.SetValue(parent, collection);
        }
        var addMethod = collection!.GetType().GetMethod("Add");
        addMethod?.Invoke(collection, new[] { child });
        return collection!;
    }

    public static TResult ParseAggregateResult<TResult>(string xml, string alias)
    {
        var doc = XDocument.Parse(xml);
        var resultElement = doc.Descendants("result").FirstOrDefault()
            ?? throw new InvalidOperationException("No <result> element in aggregate response.");

        var valueElement = resultElement.Element(alias)
            ?? resultElement.Elements().FirstOrDefault()
            ?? throw new InvalidOperationException($"Aggregate alias '{alias}' not found in result.");

        var value = valueElement.Value;
        return (TResult)Convert.ChangeType(value, typeof(TResult));
    }
}
