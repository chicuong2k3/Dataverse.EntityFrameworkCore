namespace Dataverse.EntityFrameworkCore.Types;

/// <summary>
/// Represents a Dataverse Money (currency) value.
/// </summary>
/// <remarks>
/// <para>
/// Dataverse Money fields carry both a decimal amount and an optional ISO currency code
/// (e.g. <c>"USD"</c>, <c>"EUR"</c>). The currency code corresponds to the transaction
/// currency set on the record or environment.
/// </para>
/// <para>
/// The built-in <see cref="Converters.MoneyConverter"/> handles conversion
/// between <see cref="Money"/> and the decimal sent in OData JSON /
/// received in Fetch XML results. The currency code is metadata — it is not
/// part of the serialized value.
/// </para>
/// </remarks>
public class Money
{
    /// <summary>
    /// The monetary amount.
    /// </summary>
    public decimal Value { get; set; }

    /// <summary>
    /// The ISO 4217 currency code (e.g. <c>"USD"</c>, <c>"EUR"</c>), if known.
    /// Not sent to or received from Dataverse as part of the value — for client-side use only.
    /// </summary>
    public string? CurrencyCode { get; set; }

    public Money() { }

    public Money(decimal value, string? currencyCode = null)
    {
        Value = value;
        CurrencyCode = currencyCode;
    }
}
