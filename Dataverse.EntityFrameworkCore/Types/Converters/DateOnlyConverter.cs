namespace Dataverse.EntityFrameworkCore.Types.Converters;

/// <summary>
/// Converts between <see cref="DateOnly"/> and the <see cref="DateTime"/> sent in OData JSON /
/// received in Fetch XML results.
/// </summary>
/// <remarks>
/// Dataverse does not have a native date-only type — dates are always expressed as
/// full <c>DateTime</c> values (typically with a midnight time component).
/// This converter strips the time portion when reading and produces a midnight
/// <c>DateTime</c> when writing.
/// </remarks>
public class DateOnlyConverter : IDataverseValueConverter
{
    /// <inheritdoc />
    public Type ModelType => typeof(DateOnly);

    /// <inheritdoc />
    public Type DataverseType => typeof(DateTime);

    /// <inheritdoc />
    public object? ConvertToDataverseWebApi(object? value)
    {
        if (value is DateOnly d) return new DateTime(d.Year, d.Month, d.Day);
        return value;
    }

    /// <inheritdoc />
    public object? ConvertFromDataverseResult(string? fetchXmlValue)
    {
        if (DateTime.TryParse(fetchXmlValue, out var dt))
            return DateOnly.FromDateTime(dt);
        return null;
    }
}
