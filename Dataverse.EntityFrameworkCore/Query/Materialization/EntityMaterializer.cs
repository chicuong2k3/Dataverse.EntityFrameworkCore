using System.Reflection;
using System.Xml.Linq;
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
}
