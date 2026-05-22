namespace Dataverse.EntityFrameworkCore.Query.FetchXml;

internal class IncludeNode
{
    public string NavigationName { get; init; } = "";
    public string EntitySetName { get; init; } = "";
    public string FromAttribute { get; init; } = "";
    public string ToAttribute { get; init; } = "";
    public string Alias { get; init; } = "";
    public Type EntityType { get; init; } = null!;
    public bool IsCollection { get; init; }
    public List<IncludeNode> Children { get; init; } = new();
}
