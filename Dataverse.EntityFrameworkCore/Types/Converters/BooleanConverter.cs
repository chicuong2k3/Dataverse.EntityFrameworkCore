namespace Dataverse.EntityFrameworkCore.Types.Converters;

/// <summary>
/// Converts between CLR <see cref="bool"/> and the boolean sent in OData JSON /
/// received as the string <c>"true"</c> / <c>"false"</c> in Fetch XML results.
/// </summary>
/// <remarks>
/// Dataverse Fetch XML returns boolean values as strings, not as JSON booleans.
/// This converter handles the case-insensitive string comparison (<c>"True"</c>, <c>"true"</c>,
/// <c>"TRUE"</c> all resolve to <c>true</c>).
/// </remarks>
public class BooleanConverter : IDataverseValueConverter
{
    /// <inheritdoc />
    public Type ModelType => typeof(bool);

    /// <inheritdoc />
    public Type DataverseType => typeof(bool);

    /// <inheritdoc />
    public object? ConvertToDataverseWebApi(object? value)
    {
        if (value is bool b) return b;
        return value;
    }

    /// <inheritdoc />
    public object? ConvertFromDataverseResult(string? fetchXmlValue)
    {
        return string.Equals(fetchXmlValue, "true", StringComparison.OrdinalIgnoreCase);
    }
}
