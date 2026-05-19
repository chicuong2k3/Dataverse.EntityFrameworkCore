using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Dataverse.EntityFrameworkCore.Configuration;
using Dataverse.EntityFrameworkCore.Types;

namespace Dataverse.EntityFrameworkCore.Save.Serialization;

internal static class JsonEntitySerializer
{
    /// <summary>
    /// Builds the JSON body for an OData POST/PATCH request from the given properties.
    /// FK properties are serialized as @odata.bind references; regular properties as JSON values.
    /// </summary>
    public static string CreateJsonWithProperties(PropertyEntry[] properties)
    {
        var sbContent = new StringBuilder();
        var nl = Environment.NewLine;
        const string indent = "    ";
        sbContent.Append('{');
        sbContent.Append(nl);
        for (int i = 0; i < properties.Length; i++)
        {
            var property = properties[i];
            sbContent.Append(indent);
            if (property.Metadata.IsForeignKey())
            {
                var foreignEntitySetName = property.Metadata.GetContainingForeignKeys()
                                 .First()
                                 .PrincipalEntityType.GetEntitySetName();
                var propName = property.GetODataBindPropertyName() ?? property.Metadata.GetColumnName();
                if (property.CurrentValue is null)
                    sbContent.Append($"\"{propName}\": null");
                else
                    sbContent.Append($"\"{propName}@odata.bind\": \"{foreignEntitySetName}({property.CurrentValue})\"");
            }
            else if (property.GetODataBindPropertyName() is { } propName)
            {
                var foreignEntitySetName = property.GetForeignEntitySet()
                    ?? throw new InvalidOperationException($"ForeignEntitySet not defined for {property.Metadata.Name}. Use HasDataverseLookup or HasForeignEntitySet.");
                if (property.CurrentValue is null)
                    sbContent.Append($"\"{propName}\": null");
                else
                    sbContent.Append($"\"{propName}@odata.bind\": \"{foreignEntitySetName}({property.CurrentValue})\"");
            }
            else
            {
                sbContent.Append($"\"{property.Metadata.GetColumnName()}\": {JsonSerializer.Serialize(GetCurrentConvertedValueForWrite(property))}");
            }
            if (i < properties.Length - 1)
                sbContent.Append(',');
            sbContent.Append(nl);
        }
        sbContent.Append('}');
        return sbContent.ToString();
    }

    /// <summary>
    /// Recursively collects all properties from an entity entry, including properties of complex types.
    /// </summary>
    public static PropertyEntry[] GetPropertiesRecursively(EntityEntry entry)
    {
        var properties = entry.Properties.ToArray();
        var innerProperties = entry.ComplexProperties.SelectMany(GetPropertiesRecursively).ToArray();
        return [.. properties, .. innerProperties];
    }

    private static PropertyEntry[] GetPropertiesRecursively(ComplexPropertyEntry entry)
    {
        var properties = entry.Properties.ToArray();
        var innerProperties = entry.ComplexProperties.SelectMany(GetPropertiesRecursively).ToArray();
        return [.. properties, .. innerProperties];
    }

    private static object? GetCurrentConvertedValueForWrite(PropertyEntry property)
    {
        var converter = property.Metadata.GetValueConverter();
        if (converter is null)
            return property.CurrentValue;
        if (converter is IDataverseValueConverter dataverseConverter)
            return dataverseConverter.ConvertToDataverseWebApi(property.CurrentValue);
        return converter.ConvertToProvider(property.CurrentValue);
    }
}
