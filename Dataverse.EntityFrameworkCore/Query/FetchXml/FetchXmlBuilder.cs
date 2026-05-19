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

    private static Dictionary<string, string> BuildColumnToPropertyMap(IEntityType entityType)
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
}
