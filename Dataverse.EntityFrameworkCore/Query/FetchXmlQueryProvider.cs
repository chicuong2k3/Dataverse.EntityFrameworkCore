using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using Dataverse.EntityFrameworkCore.Configuration;
using Dataverse.EntityFrameworkCore.Query.FetchXml;
using Dataverse.EntityFrameworkCore.Query.FetchXml.Visitors;
using Dataverse.EntityFrameworkCore.Query.Materialization;
using Microsoft.EntityFrameworkCore;

namespace Dataverse.EntityFrameworkCore.Query;

internal class FetchXmlQueryProvider : IDataverseQueryProvider
{
    /// <summary>
    /// Optional — when set, bypasses the reflection-based context resolution
    /// in <see cref="GetDbContext{TEntity}"/> and uses this directly.
    /// </summary>
    public DataverseDbContext? DbContext { get; set; }
    public async Task<List<TEntity>> ExecuteAsync<TEntity>(
        IQueryable<TEntity> query,
        CancellationToken cancellationToken = default)
        where TEntity : class
    {
        var dbContext = GetDbContext(query);
        var entityType = dbContext.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} not in model.");

        var entitySet = entityType.GetEntitySetName();
        var builder = new FetchXmlBuilder();
        var fetchXml = builder.BuildFromQueryable(query, entitySet, dbContext.Model);

        using var httpClient = dbContext.CreateHttpClient();
        var content = new StringContent(fetchXml, Encoding.UTF8, "application/xml");

        var response = await httpClient.PostAsync(
            $"{entitySet}?fetchXml={Uri.EscapeDataString(fetchXml)}",
            content,
            cancellationToken);

        response.EnsureSuccessStatusCode();
        var resultXml = await response.Content.ReadAsStringAsync(cancellationToken);

        return EntityMaterializer.Materialize<TEntity>(resultXml, dbContext.Model);
    }

    public async Task<TResult> ExecuteAggregateAsync<TEntity, TResult>(
        IQueryable<TEntity> query,
        CancellationToken cancellationToken = default)
        where TEntity : class
    {
        var dbContext = GetDbContext(query);
        var entityType = dbContext.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} not in model.");

        var entitySet = entityType.GetEntitySetName();

        var aggregateVisitor = new AggregateVisitor();
        aggregateVisitor.Visit(query.Expression);

        if (aggregateVisitor.AggregateType is null)
            throw new InvalidOperationException("No aggregate method found in query.");

        var attributeName = aggregateVisitor.PropertyName
            ?? entityType.FindPrimaryKey()?.Properties[0].GetColumnName()
            ?? entityType.GetProperties().First().GetColumnName();
        var alias = aggregateVisitor.Alias!;

        var columnMap = FetchXmlBuilder.BuildColumnToPropertyMapStatic(entityType);
        var whereVisitor = new WhereVisitor(columnMap);
        whereVisitor.Visit(query.Expression);

        var builder = new FetchXmlBuilder();
        var fetchXml = builder.BuildAggregate<TEntity>(null, entitySet, dbContext.Model,
            attributeName, aggregateVisitor.AggregateType, alias);

        using var httpClient = dbContext.CreateHttpClient();
        var content = new StringContent(fetchXml, Encoding.UTF8, "application/xml");

        var response = await httpClient.PostAsync(
            $"{entitySet}?fetchXml={Uri.EscapeDataString(fetchXml)}",
            content,
            cancellationToken);

        response.EnsureSuccessStatusCode();
        var resultXml = await response.Content.ReadAsStringAsync(cancellationToken);

        return EntityMaterializer.ParseAggregateResult<TResult>(resultXml, alias);
    }

    private DataverseDbContext GetDbContext<TEntity>(IQueryable<TEntity> query)
    {
        if (DbContext is not null)
            return DbContext;

        var provider = query.Provider;
        var providerType = provider.GetType();

        var contextProperty = providerType.GetProperty("DbContext",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (contextProperty?.GetValue(provider) is DataverseDbContext db)
            return db;

        var contextField = providerType.GetField("_context",
            BindingFlags.NonPublic | BindingFlags.Instance);
        if (contextField?.GetValue(provider) is DataverseDbContext db2)
            return db2;

        var t = providerType;
        while (t is not null && t != typeof(object))
        {
            foreach (var field in t.GetFields(BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (field.GetValue(provider) is DataverseDbContext db3)
                    return db3;
            }
            t = t.BaseType;
        }

        throw new InvalidOperationException(
            $"Could not resolve DataverseDbContext from query provider of type {providerType.FullName}.");
    }
}
