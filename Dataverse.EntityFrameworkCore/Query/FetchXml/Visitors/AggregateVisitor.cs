using System.Linq.Expressions;

namespace Dataverse.EntityFrameworkCore.Query.FetchXml.Visitors;

internal class AggregateVisitor : ExpressionVisitor
{
    private string? _aggregateType;
    private string? _propertyName;
    private string? _alias;

    public string? AggregateType => _aggregateType;
    public string? PropertyName => _propertyName;
    public string? Alias => _alias;

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        switch (node.Method.Name)
        {
            case "Count":
                _aggregateType = "count";
                _alias = "count";
                _propertyName = null;
                break;
            case "Sum":
                _aggregateType = "sum";
                ExtractAggregateProperty(node);
                break;
            case "Average":
                _aggregateType = "avg";
                ExtractAggregateProperty(node);
                break;
            case "Min":
                _aggregateType = "min";
                ExtractAggregateProperty(node);
                break;
            case "Max":
                _aggregateType = "max";
                ExtractAggregateProperty(node);
                break;
        }

        if (node.Arguments.Count >= 1)
            Visit(node.Arguments[0]);

        return node;
    }

    private void ExtractAggregateProperty(MethodCallExpression node)
    {
        if (node.Arguments.Count >= 2)
        {
            _propertyName = WhereVisitor.ExtractMember(node.Arguments[1]);
        }
        _alias = $"{_aggregateType}_{_propertyName ?? "value"}";
    }
}
