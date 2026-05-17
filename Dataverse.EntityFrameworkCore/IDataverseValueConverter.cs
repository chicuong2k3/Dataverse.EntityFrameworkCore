namespace Dataverse.EntityFrameworkCore;

internal interface IDataverseValueConverter
{
    internal Func<object?, object?> ConvertToDataverseWebApi { get; }
}
