using Dataverse.EntityFrameworkCore.Types;

namespace Dataverse.EntityFrameworkCore.Types.Converters;

/// <summary>
/// Converts between <see cref="OptionSetValue"/> and the integer sent in OData JSON /
/// received in Fetch XML results.
/// </summary>
public class OptionSetConverter : IDataverseValueConverter
{
    /// <inheritdoc />
    public Type ModelType => typeof(OptionSetValue);

    /// <inheritdoc />
    public Type DataverseType => typeof(int);

    /// <inheritdoc />
    public object? ConvertToDataverseWebApi(object? value)
    {
        if (value is OptionSetValue osv) return osv.Value;
        return value;
    }

    /// <inheritdoc />
    public object? ConvertFromDataverseResult(string? fetchXmlValue)
    {
        if (int.TryParse(fetchXmlValue, out var intValue))
            return new OptionSetValue(intValue);
        return null;
    }
}
