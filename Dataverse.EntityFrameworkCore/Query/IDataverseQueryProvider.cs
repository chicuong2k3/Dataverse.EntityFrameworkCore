namespace Dataverse.EntityFrameworkCore.Query;

public interface IDataverseQueryProvider
{
    Task<List<TEntity>> ExecuteAsync<TEntity>(
        IQueryable<TEntity> query,
        CancellationToken cancellationToken = default)
        where TEntity : class;
}
