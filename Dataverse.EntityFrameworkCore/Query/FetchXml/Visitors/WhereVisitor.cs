using System.Linq.Expressions;
using System.Reflection;

namespace Dataverse.EntityFrameworkCore.Query.FetchXml.Visitors;

internal class WhereVisitor : ExpressionVisitor
{
    private readonly List<string> _filters = new();

    private readonly Dictionary<string, string> _columnToPropertyMap;

    public IReadOnlyList<string> Filters => _filters;

    public WhereVisitor(Dictionary<string, string> columnToPropertyMap)
    {
        _columnToPropertyMap = columnToPropertyMap;
    }

    protected override Expression VisitBinary(BinaryExpression node)
    {
        if (node.NodeType == ExpressionType.Equal)
            VisitEquality(node);
        else if (node.NodeType == ExpressionType.AndAlso)
        {
            Visit(node.Left);
            Visit(node.Right);
        }
        else if (node.NodeType == ExpressionType.GreaterThan)
            VisitComparison(node, "gt");
        else if (node.NodeType == ExpressionType.LessThan)
            VisitComparison(node, "lt");
        else if (node.NodeType == ExpressionType.GreaterThanOrEqual)
            VisitComparison(node, "ge");
        else if (node.NodeType == ExpressionType.LessThanOrEqual)
            VisitComparison(node, "le");

        return node;
    }

    private void VisitEquality(BinaryExpression node)
    {
        var member = ExtractMember(node.Left) ?? ExtractMember(node.Right);
        var value = ExtractConstant(node.Right) ?? ExtractConstant(node.Left);
        if (member is not null && value is not null)
        {
            var attributeName = GetAttributeName(member);
            _filters.Add($"<condition attribute='{attributeName}' operator='eq' value='{EscapeXml(value)}' />");
        }
    }

    private void VisitComparison(BinaryExpression node, string op)
    {
        var member = ExtractMember(node.Left);
        var value = ExtractConstant(node.Right);
        if (member is not null && value is not null)
        {
            var attributeName = GetAttributeName(member);
            _filters.Add($"<condition attribute='{attributeName}' operator='{op}' value='{EscapeXml(value)}' />");
        }
    }

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        if (node.Method.Name == "Contains" && node.Method.DeclaringType == typeof(string))
        {
            var member = ExtractMember(node.Object);
            var value = ExtractConstant(node.Arguments[0]);
            if (member is not null && value is not null)
            {
                var attributeName = GetAttributeName(member);
                _filters.Add($"<condition attribute='{attributeName}' operator='like' value='%{EscapeXml(value)}%' />");
            }
            return node;
        }
        if (node.Method.Name == "Where" && node.Arguments.Count >= 2)
        {
            Visit(node.Arguments[1]);
        }
        // Traverse into arguments for all method calls so predicates inside
        // Queryable.Where / Queryable.OrderBy chain are reached.
        return base.VisitMethodCall(node);
    }

    private string GetAttributeName(string propertyName)
    {
        if (_columnToPropertyMap.TryGetValue(propertyName, out var mapped))
            return mapped;
        return char.ToLowerInvariant(propertyName[0]) + propertyName[1..];
    }

    internal static string? ExtractMember(Expression? expr)
    {
        if (expr is MemberExpression me)
            return me.Member.Name;
        if (expr is UnaryExpression ue && ue.Operand is MemberExpression me2)
            return me2.Member.Name;
        if (expr is UnaryExpression ue2 && ue2.NodeType == ExpressionType.Convert && ue2.Operand is MemberExpression me3)
            return me3.Member.Name;
        if (expr is UnaryExpression ue3 && ue3.NodeType == ExpressionType.Quote && ue3.Operand is LambdaExpression lambda)
            return ExtractMember(lambda.Body);
        if (expr is LambdaExpression le)
            return ExtractMember(le.Body);
        return null;
    }

    internal static string? ExtractConstant(Expression? expr)
    {
        if (expr is ConstantExpression ce)
            return ce.Value?.ToString();
        if (expr is MemberExpression me)
        {
            if (me.Expression is ConstantExpression ce2)
            {
                var field = me.Member as FieldInfo;
                var value = field?.GetValue(ce2.Value);
                return value?.ToString();
            }
            if (me.Expression is MemberExpression innerMe && innerMe.Expression is ConstantExpression innerCe)
            {
                var innerField = innerMe.Member as FieldInfo;
                var closureObj = innerField?.GetValue(innerCe.Value);
                var field = me.Member as FieldInfo;
                var value = field?.GetValue(closureObj);
                return value?.ToString();
            }
        }
        try
        {
            var lambda = Expression.Lambda(expr!);
            var compiled = lambda.Compile();
            return compiled.DynamicInvoke()?.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static string EscapeXml(string value)
    {
        return System.Net.WebUtility.HtmlEncode(value);
    }
}
