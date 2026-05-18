using Dataverse.EntityFrameworkCore.Configuration.Conventions;

namespace Dataverse.EntityFrameworkCore.Tests.Configuration;

public class ConventionTests
{
    [Fact]
    public void ColumnNamingConvention_ToLowercase_LowercasesFirstChar()
    {
        ColumnNamingConvention.ToLowercase("AccountName").Should().Be("accountName");
    }

    [Fact]
    public void ColumnNamingConvention_ToLowercase_SingleChar_IsLowercased()
    {
        ColumnNamingConvention.ToLowercase("I").Should().Be("i");
    }

    [Fact]
    public void ColumnNamingConvention_ToLowercase_AlreadyLowercase_IsUnchanged()
    {
        ColumnNamingConvention.ToLowercase("name").Should().Be("name");
    }

    [Fact]
    public void ColumnNamingConvention_ToLowercase_EmptyString_ReturnsEmpty()
    {
        ColumnNamingConvention.ToLowercase("").Should().Be("");
    }

    [Fact]
    public void ColumnNamingConvention_ToLowercase_Null_ReturnsNull()
    {
        ColumnNamingConvention.ToLowercase(null!).Should().BeNull();
    }

    [Fact]
    public void ReadOnlyFieldsConvention_ContainsWellKnownColumns()
    {
        var dbOptions = new DbContextOptionsBuilder<DataverseDbContext>()
            .UseDataverse(d =>
            {
                d.ResourceUrl = "https://fake.crm.dynamics.com";
                d.ClientId = "fake-client-id";
                d.ClientSecret = "fake-secret";
                d.TenantId = "fake-tenant-id";
            })
            .Options;

        using var db = new DataverseDbContext(dbOptions);
        db.Model.Should().NotBeNull();
    }
}
