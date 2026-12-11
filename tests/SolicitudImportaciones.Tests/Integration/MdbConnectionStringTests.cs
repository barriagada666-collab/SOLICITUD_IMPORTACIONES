using SolicitudImportaciones.Infrastructure.Migration;
using Xunit;

namespace SolicitudImportaciones.Tests.Integration;

public sealed class MdbConnectionStringTests
{
    [Fact]
    public void BuildOleDbConnectionStringUsesAceJetCompatibleReadOnlyProperties()
    {
        string connectionString = MdbMigrationService.BuildOleDbConnectionString(
            "Microsoft.ACE.OLEDB.16.0",
            @"C:\temp\BDPañol.mdb;backup");

        Assert.Contains("Data Source=", connectionString, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DataSource=", connectionString, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Mode=Read", connectionString, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Connect Timeout", connectionString, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(@"C:\temp\BDPañol.mdb;backup", connectionString, StringComparison.Ordinal);
    }
}
