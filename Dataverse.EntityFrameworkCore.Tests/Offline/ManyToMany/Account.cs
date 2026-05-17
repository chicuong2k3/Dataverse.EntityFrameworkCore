using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Dataverse.EntityFrameworkCore.Tests.Offline.ManyToMany;
internal class Account
{
    public Guid Id { get; set; }

    public List<Cnae> Cnaes { get; set; } = [];
}
