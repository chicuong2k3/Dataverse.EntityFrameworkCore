namespace Dataverse.EntityFrameworkCore.Types;

/// <summary>
/// Standalone two-way value converter between CLR model types and Dataverse Web API representations.
/// </summary>
/// <remarks>
/// <para>
/// Unlike EF Core's built-in <c>ValueConverter</c>, this interface is not coupled to
/// the EF Core storage pipeline. It is used directly by the Dataverse write layer
/// (<see cref="Save.Serialization.JsonEntitySerializer"/>) and read layer
/// (<see cref="Query.Materialization.EntityMaterializer"/>) to convert values
/// without going through EF Core's provider abstractions.
/// </para>
/// <para>
/// Implementations must be <b>stateless and thread-safe</b> — a single instance
/// is shared across all concurrent requests.
/// </para>
/// <para>
/// Built-in implementations for common Dataverse types
/// (<see cref="OptionSetValue"/>, <see cref="EntityReference"/>, <see cref="Money"/>,
/// <see cref="DateOnly"/>, <see cref="bool"/>) are provided in the
/// <see cref="Converters"/> namespace.
/// </para>
/// </remarks>
public interface IDataverseValueConverter
{
    /// <summary>
    /// Converts a CLR model value to the format expected in an OData JSON request body.
    /// </summary>
    /// <param name="value">The model value (e.g. <see cref="OptionSetValue"/> or <see cref="EntityReference"/>).</param>
    /// <returns>
    /// The primitive value to serialize into JSON.
    /// For example, an <see cref="OptionSetValue"/> with <c>Value = 123</c> returns <c>123</c> (an <c>int</c>).
    /// </returns>
    object? ConvertToDataverseWebApi(object? value);

    /// <summary>
    /// Converts a string value from a Fetch XML result back to a CLR model value.
    /// </summary>
    /// <param name="fetchXmlValue">
    /// The attribute value string from a Fetch XML <c>&lt;row&gt;</c> element.
    /// May be <c>null</c> if the attribute was not present in the result.
    /// </param>
    /// <returns>
    /// The typed model value, or <c>null</c> if the string could not be parsed.
    /// For example, <c>"123"</c> returns <c>new OptionSetValue(123)</c>.
    /// </returns>
    object? ConvertFromDataverseResult(string? fetchXmlValue);

    /// <summary>
    /// The CLR type in the EF Core model (e.g. <see cref="OptionSetValue"/>, <see cref="EntityReference"/>,
    /// <see cref="DateTime"/>, <see cref="bool"/>).
    /// </summary>
    Type ModelType { get; }

    /// <summary>
    /// The Dataverse Web API primitive type this converter maps to
    /// (e.g. <c>typeof(int)</c> for <see cref="OptionSetValue"/>, <c>typeof(Guid)</c> for <see cref="EntityReference"/>).
    /// </summary>
    Type DataverseType { get; }
}
