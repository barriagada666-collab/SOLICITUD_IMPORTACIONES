using SolicitudImportaciones.Infrastructure.Diagnostics;
using Xunit;

namespace SolicitudImportaciones.Tests.Unit;

public sealed class AppLoggerTests
{
    [Fact]
    public void ErrorWritesToDailyModuleOperationLog()
    {
        string previousDirectory = Directory.GetParent(AppLogger.ErrorsDirectory)?.FullName
            ?? throw new InvalidOperationException("No se pudo determinar la carpeta original de registros.");
        string temporaryDirectory = Path.Combine(Path.GetTempPath(), "SolImpLoggerTest", Guid.NewGuid().ToString("N"));
        AppLogger.ConfigureDirectory(temporaryDirectory);

        try
        {
            string? errorPath = AppLogger.Error(
                "AccessImport",
                "ImportFromMdb",
                "Fallo sintético de prueba; Password=visible-secret",
                new InvalidOperationException("ACE no disponible; User ID='visible-user'; Token=\"visible-token\""));

            string expectedPath = AppLogger.GetErrorLogPath("AccessImport", "ImportFromMdb");
            Assert.Equal(expectedPath, errorPath);
            string contents = File.ReadAllText(errorPath!);
            Assert.StartsWith(Path.Combine(temporaryDirectory, "Errors"), AppLogger.ErrorsDirectory, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Fallo sintético de prueba", contents, StringComparison.Ordinal);
            Assert.Contains("ACE no disponible", contents, StringComparison.Ordinal);
            Assert.Contains("<redacted>", contents, StringComparison.Ordinal);
            Assert.DoesNotContain("visible-secret", contents, StringComparison.Ordinal);
            Assert.DoesNotContain("visible-user", contents, StringComparison.Ordinal);
            Assert.DoesNotContain("visible-token", contents, StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(temporaryDirectory, $"app_{DateTime.Now:yyyyMMdd}.log")));
        }
        finally
        {
            AppLogger.ConfigureDirectory(previousDirectory);
            if (Directory.Exists(temporaryDirectory))
            {
                Directory.Delete(temporaryDirectory, recursive: true);
            }
        }
    }
}
