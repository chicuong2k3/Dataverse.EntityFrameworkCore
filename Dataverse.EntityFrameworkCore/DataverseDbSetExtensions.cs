using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Xml.Linq;

namespace Dataverse.EntityFrameworkCore;

public static class DataverseDbSetExtensions {
    private const DynamicallyAccessedMemberTypes DynamicallyAccessedMemberTypes =
       System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicConstructors
       | System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.NonPublicConstructors
       | System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicProperties
       | System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicFields
       | System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.NonPublicProperties
       | System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.NonPublicFields
       | System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.Interfaces;

    public static async Task<ChoiceOption[]> GetIntOptionsAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes)] TEntity>(
       this DbSet<TEntity> set,
       Expression<Func<TEntity, object?>> memberExpression)
       where TEntity : class
    {
        return await GetOptionsAsyncInternal(set, memberExpression);
    }

    public static async Task<ChoiceOption<TEnum>[]> GetEnumOptionsAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes)] TEntity, TEnum>(
        this DbSet<TEntity> set,
        Expression<Func<TEntity, IEnumerable<TEnum>?>> memberExpression)
        where TEntity : class where TEnum : struct
    {
        var choices = await GetOptionsAsyncInternal(set, memberExpression);
        return choices.Select(c => c.To<TEnum>()).ToArray();
    }

    public static async Task<ChoiceOption<TEnum>[]> GetEnumOptionsAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes)] TEntity, TEnum>(
        this DbSet<TEntity> set,
        Expression<Func<TEntity, TEnum?>> memberExpression)
        where TEntity : class where TEnum : struct
    {
        var choices = await GetOptionsAsyncInternal(set, memberExpression);
        return choices.Select(c => c.To<TEnum>()).ToArray();
    }

    public static async Task<ChoiceOption<TEnum>[]> GetEnumOptionsAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes)] TEntity, TEnum>(
        this DbSet<TEntity> set,
        Expression<Func<TEntity, TEnum>> memberExpression)
        where TEntity : class where TEnum : struct
    {
        var choices = await GetOptionsAsyncInternal(set, memberExpression);
        return choices.Select(c => c.To<TEnum>()).ToArray();
    }


    private static async Task<ChoiceOption[]> GetOptionsAsyncInternal<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes)] TEntity, TProperty>(
       IInfrastructure<IServiceProvider> set,
       Expression<Func<TEntity, TProperty>> expression) where TEntity : class
    {
        var dbContext = set.GetService<ICurrentDbContext>().Context;
        var entityType = dbContext.Model.FindEntityType(typeof(TEntity))!;
        var tableName = entityType.GetTableName();

        if (expression.Body is not MemberExpression memberExpression)
        {
            memberExpression = ((expression.Body as UnaryExpression)!.Operand as MemberExpression)!;
        }
        var memberInfo = memberExpression.Member;
        var columnName = entityType.FindProperty(memberInfo)!.GetColumnName();

        var fetchXml = $"""
            <fetch mapping='logical'>
              <entity name='choicelabels'>
                <attribute name='choicevalue' />
                <attribute name='choicename' />
                <filter type='and'>
                  <condition attribute='tablename' operator='eq' value='{tableName}' />
                  <condition attribute='columnname' operator='eq' value='{columnName}' />
                </filter>
              </entity>
            </fetch>
            """;

        var dataverseDb = dbContext as DataverseDbContext
            ?? throw new InvalidOperationException("DbContext must be a DataverseDbContext.");
        var resultXml = await dataverseDb.ExecuteFetchXmlAsync("choicelabels", fetchXml);

        var doc = XDocument.Parse(resultXml);
        return doc.Descendants("row")
            .Select(row => new ChoiceOption
            {
                Value = int.Parse(row.Attribute("choicevalue")!.Value),
                Name = row.Attribute("choicename")!.Value
            })
            .ToArray();
    }

}
