using System.Linq.Expressions;

namespace Dataverse.EntityFrameworkCore.Query.FetchXml.Visitors;

internal class OrderByVisitor : ExpressionVisitor
{
    private readonly List<(string Attribute, bool Descending)> _orders = new();

    public IReadOnlyList<(string Attribute, bool Descending)> Orders => _orders;

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        if (node.Method.Name is "OrderBy" or "ThenBy" or "OrderByDescending" or "ThenByDescending")
        {
            var descending = node.Method.Name.Contains("Descending");
            var memberName = WhereVisitor.ExtractMember(node.Arguments[1]);
            if (memberName is not null)
                _orders.Add((memberName, descending));

            Visit(node.Arguments[0]);
        }
        return node;
    }
}
