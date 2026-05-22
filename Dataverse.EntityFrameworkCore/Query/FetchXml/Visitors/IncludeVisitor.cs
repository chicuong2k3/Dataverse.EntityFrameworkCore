using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dataverse.EntityFrameworkCore.Query.FetchXml.Visitors;

internal class IncludeVisitor : ExpressionVisitor
{
    private readonly IModel _model;
    private readonly IEntityType _rootEntityType;
    private readonly List<IncludeNode> _roots = new();
    private readonly Stack<IncludeNode> _stack = new();

    public IReadOnlyList<IncludeNode> Roots => _roots;

    public IncludeVisitor(IModel model, Type rootEntityType)
    {
        _model = model;
        _rootEntityType = model.FindEntityType(rootEntityType)
            ?? throw new InvalidOperationException($"Entity type {rootEntityType.Name} not in model.");
    }

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        // Recurse into source first so inner Include is processed before outer ThenInclude
        if (node.Arguments.Count >= 1)
            Visit(node.Arguments[0]);

        if (node.Method.Name == "Include" && node.Arguments.Count >= 2)
        {
            VisitInclude(node, isThenInclude: false);
        }
        else if (node.Method.Name == "ThenInclude" && node.Arguments.Count >= 2)
        {
            VisitInclude(node, isThenInclude: true);
        }

        return node;
    }

    private void VisitInclude(MethodCallExpression node, bool isThenInclude)
    {
        var memberName = WhereVisitor.ExtractMember(node.Arguments[1]);
        if (memberName is null) return;

        // Find the parent node for ThenInclude: use stack if available, otherwise find deepest node in tree
        IncludeNode? parentNode = null;
        if (isThenInclude)
            parentNode = _stack.Count > 0 ? _stack.Peek() : GetDeepestNode();

        IEntityType currentEntityType;
        if (parentNode is not null)
        {
            currentEntityType = _model.FindEntityType(parentNode.EntityType)
                ?? _rootEntityType;
        }
        else
        {
            currentEntityType = _rootEntityType;
        }

        var navigation = currentEntityType.FindNavigation(memberName);
        if (navigation is null) return;

        var targetType = navigation.TargetEntityType;
        var fk = navigation.ForeignKey;
        var fromAttr = fk.Properties[0].GetColumnName();
        var toAttr = fk.PrincipalKey.Properties[0].GetColumnName();

        var alias = BuildAlias(memberName, parentNode);

        var node_ = new IncludeNode
        {
            NavigationName = memberName,
            EntitySetName = targetType.GetEntitySetName(),
            FromAttribute = fromAttr,
            ToAttribute = toAttr,
            Alias = alias,
            EntityType = targetType.ClrType,
            IsCollection = navigation.IsCollection
        };

        if (parentNode is not null)
        {
            parentNode.Children.Add(node_);
        }
        else
        {
            _roots.Add(node_);
        }

        _stack.Push(node_);
        Visit(node.Arguments[1]); // Walk into the lambda to find nested ThenInclude
        _stack.Pop();
    }

    private IncludeNode? GetDeepestNode()
    {
        if (_roots.Count == 0) return null;
        var node = _roots[^1];
        while (node.Children.Count > 0)
            node = node.Children[^1];
        return node;
    }

    private static string BuildAlias(string memberName, IncludeNode? parent)
    {
        if (parent is not null)
            return $"{parent.Alias}.{char.ToLowerInvariant(memberName[0]) + memberName[1..]}";
        return char.ToLowerInvariant(memberName[0]) + memberName[1..];
    }
}
