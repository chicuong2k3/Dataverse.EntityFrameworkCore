using Dataverse.EntityFrameworkCore.Types;

namespace Dataverse.EntityFrameworkCore.Types.Converters;

/// <summary>
/// Converts between <see cref="Money"/> and the decimal sent in OData JSON /
/// received in Fetch XML results.
/// </summary>
public class MoneyConverter : IDataverseValueConverter
{
    /// <inheritdoc />
    public Type ModelType => typeof(Money);

    /// <inheritdoc />
    public Type DataverseType => typeof(decimal);

    /// <inheritdoc />
    public object? ConvertToDataverseWebApi(object? value)
    {
        if (value is Money m) return m.Value;
        return value;
    }

    /// <inheritdoc />
    public object? ConvertFromDataverseResult(string? fetchXmlValue)
    {
        if (decimal.TryParse(fetchXmlValue, out var dec))
            return new Money(dec);
        return null;
    }
}
