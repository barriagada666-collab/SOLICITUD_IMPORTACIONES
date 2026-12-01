using SolicitudImportaciones.Application.Interfaces;

namespace SolicitudImportaciones.Application.Services;

/// <summary>Diagnóstico previo de archivos de base de datos SQLite WAL v3 y conectividad de rutas locales o UNC.</summary>
public sealed record DatabaseProbeResult(bool Ok, string Summary, IReadOnlyList<string> Checks, IReadOnlyList<string> Errors);

/// <summary>Validador de rutas de configuración, bases SQLite WAL v3 y archivos Access.</summary>
public static class SettingsDiagnosticsService
{
    /// <summary>Valida formato de ruta y accesibilidad de carpeta destino para una base SQLite.</summary>
    public static DatabaseProbeResult ValidateSqliteTargetPath(string? dbPath)
    {
        List<string> checks = [];
        List<string> errors = [];

        if (string.IsNullOrWhiteSpace(dbPath))
        {
            errors.Add("La ruta de la base de datos SQLite no puede estar vacía.");
            return new DatabaseProbeResult(false, "Ruta inválida.", checks, errors);
        }

        string ext = Path.GetExtension(dbPath.Trim());
        if (!ext.Equals(".db", StringComparison.OrdinalIgnoreCase) &&
            !ext.Equals(".sqlite", StringComparison.OrdinalIgnoreCase) &&
            !ext.Equals(".sqlite3", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("La extensión del archivo debe ser .db, .sqlite o .sqlite3.");
            return new DatabaseProbeResult(false, "Extensión no compatible.", checks, errors);
        }

        string fullPath = Path.GetFullPath(dbPath.Trim());
        string? dir = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrWhiteSpace(dir))
        {
            errors.Add("No se pudo determinar la carpeta contenedora.");
        }
        else if (Directory.Exists(dir))
        {
            checks.Add($"Carpeta accesible: {dir}");
        }
        else
        {
            try
            {
                Directory.CreateDirectory(dir);
                checks.Add($"Carpeta creada/verificada: {dir}");
            }
            catch (Exception ex)
            {
                errors.Add($"No es posible acceder ni crear la carpeta '{dir}': {ex.Message}");
            }
        }

        if (File.Exists(fullPath))
        {
            FileInfo fi = new(fullPath);
            checks.Add($"Archivo existente detectado ({fi.Length:N0} bytes).");
        }
        else
        {
            checks.Add("Se inicializará una base SQLite WAL v3 nueva con el esquema completo.");
        }

        bool ok = errors.Count == 0;
        return new DatabaseProbeResult(ok, ok ? "Ruta SQLite verificada." : "Error al verificar ruta.", checks, errors);
    }
}
