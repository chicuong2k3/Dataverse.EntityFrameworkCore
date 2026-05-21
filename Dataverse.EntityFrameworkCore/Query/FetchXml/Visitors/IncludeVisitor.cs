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
        if (node.Method.Name == "Include" && node.Arguments.Count >= 2)
        {
            VisitInclude(node, isThenInclude: false);
        }
        else if (node.Method.Name == "ThenInclude" && node.Arguments.Count >= 2)
        {
            VisitInclude(node, isThenInclude: true);
        }

        // Continue walking into the source queryable
        if (node.Arguments.Count >= 1)
            Visit(node.Arguments[0]);

        return node;
    }

    private void VisitInclude(MethodCallExpression node, bool isThenInclude)
    {
        var memberName = WhereVisitor.ExtractMember(node.Arguments[1]);
        if (memberName is null) return;

        IEntityType currentEntityType;
        if (isThenInclude && _stack.Count > 0)
        {
            currentEntityType = _model.FindEntityType(_stack.Peek().EntityType)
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

        var alias = BuildAlias(memberName, isThenInclude);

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

        if (isThenInclude && _stack.Count > 0)
        {
            _stack.Peek().Children.Add(node_);
        }
        else
        {
            _roots.Add(node_);
        }

        _stack.Push(node_);
        Visit(node.Arguments[1]); // Walk into the lambda to find nested ThenInclude
        _stack.Pop();
    }

    private string BuildAlias(string memberName, bool isThenInclude)
    {
        if (isThenInclude && _stack.Count > 0)
            return $"{_stack.Peek().Alias}.{char.ToLowerInvariant(memberName[0]) + memberName[1..]}";
        return char.ToLowerInvariant(memberName[0]) + memberName[1..];
    }
}
