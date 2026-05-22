namespace Dataverse.EntityFrameworkCore.Query;

public interface IDataverseQueryProvider
{
    Task<List<TEntity>> ExecuteAsync<TEntity>(
        IQueryable<TEntity> query,
        CancellationToken cancellationToken = default)
        where TEntity : class;

    Task<TResult> ExecuteAggregateAsync<TEntity, TResult>(
        IQueryable<TEntity> query,
        CancellationToken cancellationToken = default)
        where TEntity : class;
}
