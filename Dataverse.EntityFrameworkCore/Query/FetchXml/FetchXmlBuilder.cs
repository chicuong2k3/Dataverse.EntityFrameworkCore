using System.Linq.Expressions;
using System.Text;
using Dataverse.EntityFrameworkCore.Configuration;
using Dataverse.EntityFrameworkCore.Query.FetchXml.Visitors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dataverse.EntityFrameworkCore.Query.FetchXml;

public class FetchXmlBuilder
{
    public string BuildFromExpression<TEntity>(
        Expression<Func<TEntity, bool>> predicate,
        string entitySet,
        IModel model) where TEntity : class
    {
        var entityType = model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} not in model.");

        var columnMap = BuildColumnToPropertyMap(entityType);
        var whereVisitor = new WhereVisitor(columnMap);
        whereVisitor.Visit(predicate);

        var attributes = entityType.GetProperties()
            .Select(p => p.GetColumnName())
            .ToArray();

        var sb = new StringBuilder();
        sb.AppendLine("<fetch mapping='logical'>");
        sb.AppendLine($"  <entity name='{entitySet}'>");

        foreach (var attr in attributes)
            sb.AppendLine($"    <attribute name='{attr}' />");

        if (whereVisitor.Filters.Count > 0)
        {
            sb.AppendLine("    <filter>");
            foreach (var filter in whereVisitor.Filters)
                sb.AppendLine($"      {filter}");
            sb.AppendLine("    </filter>");
        }

        sb.AppendLine("  </entity>");
        sb.AppendLine("</fetch>");

        return sb.ToString();
    }

    public string BuildFromQueryable<TEntity>(
        IQueryable<TEntity> query,
        string entitySet,
        IModel model) where TEntity : class
    {
        var expression = query.Expression;

        var entityType = model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} not in model.");

        var columnMap = BuildColumnToPropertyMap(entityType);
        var whereVisitor = new WhereVisitor(columnMap);
        var orderByVisitor = new OrderByVisitor();

        orderByVisitor.Visit(expression);
        whereVisitor.Visit(expression);

        var includeVisitor = new IncludeVisitor(model, typeof(TEntity));
        includeVisitor.Visit(expression);

        var attributes = entityType.GetProperties()
            .Select(p => p.GetColumnName())
            .ToArray();

        var sb = new StringBuilder();
        sb.AppendLine("<fetch mapping='logical'>");
        sb.AppendLine($"  <entity name='{entitySet}'>");

        foreach (var attr in attributes)
            sb.AppendLine($"    <attribute name='{attr}' />");

        if (includeVisitor.Roots.Count > 0)
            BuildLinkEntities(sb, includeVisitor.Roots, indent: 4);

        if (whereVisitor.Filters.Count > 0)
        {
            sb.AppendLine("    <filter type='and'>");
            foreach (var filter in whereVisitor.Filters)
                sb.AppendLine($"      {filter}");
            sb.AppendLine("    </filter>");
        }

        if (orderByVisitor.Orders.Count > 0)
        {
            foreach (var (attr, desc) in orderByVisitor.Orders)
                sb.AppendLine($"    <order attribute='{attr}' descending='{desc.ToString().ToLower()}' />");
        }

        sb.AppendLine("  </entity>");
        sb.AppendLine("</fetch>");

        return sb.ToString();
    }

    private static void BuildLinkEntities(StringBuilder sb, IReadOnlyList<IncludeNode> nodes, int indent)
    {
        var prefix = new string(' ', indent);
        foreach (var node in nodes)
        {
            sb.AppendLine($"{prefix}<link-entity name='{node.EntitySetName}' from='{node.FromAttribute}' to='{node.ToAttribute}' alias='{node.Alias}'>");

            sb.AppendLine($"{prefix}  <attribute name='{node.FromAttribute}' />");

            if (node.Children.Count > 0)
                BuildLinkEntities(sb, node.Children, indent + 2);

            sb.AppendLine($"{prefix}</link-entity>");
        }
    }

    public string BuildAggregate<TEntity>(
        Expression<Func<TEntity, bool>>? predicate,
        string entitySet,
        IModel model,
        string attributeName,
        string aggregateType,
        string alias) where TEntity : class
    {
        var entityType = model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} not in model.");

        var columnMap = BuildColumnToPropertyMapStatic(entityType);
        var whereVisitor = new WhereVisitor(columnMap);
        if (predicate is not null)
            whereVisitor.Visit(predicate);

        var sb = new StringBuilder();
        sb.AppendLine("<fetch mapping='logical' aggregate='true'>");
        sb.AppendLine($"  <entity name='{entitySet}'>");
        sb.AppendLine($"    <attribute name='{attributeName}' aggregate='{aggregateType}' alias='{alias}' />");

        if (whereVisitor.Filters.Count > 0)
        {
            sb.AppendLine("    <filter type='and'>");
            foreach (var filter in whereVisitor.Filters)
                sb.AppendLine($"      {filter}");
            sb.AppendLine("    </filter>");
        }

        sb.AppendLine("  </entity>");
        sb.AppendLine("</fetch>");

        return sb.ToString();
    }

    internal static IReadOnlyList<IncludeNode> GetIncludeNodes<TEntity>(IQueryable<TEntity> query, IModel model)
    {
        var includeVisitor = new IncludeVisitor(model, typeof(TEntity));
        includeVisitor.Visit(query.Expression);
        return includeVisitor.Roots;
    }

    internal static Dictionary<string, string> BuildColumnToPropertyMapStatic(IEntityType entityType)
    {
        var map = new Dictionary<string, string>();
        foreach (var prop in entityType.GetProperties())
        {
            var columnName = prop.GetColumnName();
            if (prop.PropertyInfo is not null && columnName != prop.PropertyInfo.Name)
            {
                map[prop.PropertyInfo.Name] = columnName;
            }
        }
        return map;
    }

    private static Dictionary<string, string> BuildColumnToPropertyMap(IEntityType entityType)
        => BuildColumnToPropertyMapStatic(entityType);
}
