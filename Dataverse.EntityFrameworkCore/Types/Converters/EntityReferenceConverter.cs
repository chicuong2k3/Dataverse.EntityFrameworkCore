using Dataverse.EntityFrameworkCore.Types;

namespace Dataverse.EntityFrameworkCore.Types.Converters;

/// <summary>
/// Converts between <see cref="EntityReference"/> and the GUID sent in OData bind
/// references / received in Fetch XML results.
/// </summary>
public class EntityReferenceConverter : IDataverseValueConverter
{
    /// <inheritdoc />
    public Type ModelType => typeof(EntityReference);

    /// <inheritdoc />
    public Type DataverseType => typeof(Guid);

    /// <inheritdoc />
    public object? ConvertToDataverseWebApi(object? value)
    {
        if (value is EntityReference er) return er.Id;
        return value;
    }

    /// <inheritdoc />
    public object? ConvertFromDataverseResult(string? fetchXmlValue)
    {
        if (Guid.TryParse(fetchXmlValue, out var guid))
            return new EntityReference(guid);
        return null;
    }
}
