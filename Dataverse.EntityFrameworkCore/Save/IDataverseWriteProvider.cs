namespace Dataverse.EntityFrameworkCore.Save;

public interface IDataverseWriteProvider
{
    Task<int> SaveChangesAsync(DataverseDbContext context, CancellationToken cancellationToken);
}
