namespace Dataverse.EntityFrameworkCore.Types;

/// <summary>
/// Represents a Dataverse OptionSet (picklist) value.
/// </summary>
/// <remarks>
/// <para>
/// In Dataverse, OptionSets are integer-backed enumerated fields with an optional
/// display label. Use this type in your entity model for properties mapped to
/// Dataverse picklist or status fields.
/// </para>
/// <para>
/// The built-in <see cref="Converters.OptionSetConverter"/> handles conversion
/// between <see cref="OptionSetValue"/> and the integer sent in OData JSON /
/// received in Fetch XML results.
/// </para>
/// </remarks>
public class OptionSetValue
{
    /// <summary>
    /// The integer value of the OptionSet choice.
    /// </summary>
    public int Value { get; set; }

    /// <summary>
    /// The display label for the choice, if known.
    /// Not sent to or received from Dataverse — for client-side use only.
    /// </summary>
    public string? Label { get; set; }

    public OptionSetValue() { }

    public OptionSetValue(int value, string? label = null)
    {
        Value = value;
        Label = label;
    }
}
