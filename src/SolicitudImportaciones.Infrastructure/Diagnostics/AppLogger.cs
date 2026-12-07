using System.Globalization;
using System.Text;

namespace SolicitudImportaciones.Infrastructure.Diagnostics;

/// <summary>Registrador estructurado de eventos, métricas críticas, advertencias y errores locales sin exponer credenciales.</summary>
public static class AppLogger
{
    private const int RetentionDays = 14;
    private static readonly Lock Sync = new();
    private static string _logsDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Cambiaso",
        "SolicitudImportaciones",
        "Logs");
    private static string _lastCleanupDay = string.Empty;

    public static void ConfigureDirectory(string logsDirectory)
    {
        if (!string.IsNullOrWhiteSpace(logsDirectory))
        {
            lock (Sync)
            {
                _logsDir = logsDirectory;
                _lastCleanupDay = string.Empty;
            }
        }
    }

    public static void Info(string message) => Write("INFO", "Sistema", "General", message, null);

    public static void Info(string module, string operation, string message) => Write("INFO", module, operation, message, null);

    public static void Warn(string message) => Write("WARN", "Sistema", "General", message, null);

    public static void Warn(string module, string operation, string message) => Write("WARN", module, operation, message, null);

    public static void Metric(string module, string operation, long elapsedMs, string? context = null)
    {
        string msg = string.IsNullOrWhiteSpace(context)
            ? $"duracion={elapsedMs}ms"
            : $"duracion={elapsedMs}ms | {context}";
        Write("METRIC", module, operation, msg, null);
    }

    public static void Error(string message, Exception? ex = null) => Write("ERROR", "Sistema", "Excepcion", message, ex);

    public static void Error(string module, string operation, string message, Exception? ex = null) => Write("ERROR", module, operation, message, ex);

    private static void Write(string level, string module, string operation, string message, Exception? ex)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(_logsDir);
                DateTime now = DateTime.Now;
                string dayStamp = now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
                string file = Path.Combine(_logsDir, $"app_{dayStamp}.log");

                StringBuilder sb = new();
                sb.Append(now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
                sb.Append(" [").Append(level).Append("] ");
                sb.Append('[').Append(SanitizeField(module)).Append('/').Append(SanitizeField(operation)).Append("] ");
                sb.AppendLine(SanitizeMessage(message));
                if (ex is not null)
                {
                    sb.AppendLine(ex.ToString());
                }

                File.AppendAllText(file, sb.ToString(), Encoding.UTF8);

                if (!string.Equals(_lastCleanupDay, dayStamp, StringComparison.Ordinal))
                {
                    _lastCleanupDay = dayStamp;
                    CleanupOldLogsLocked(now.Date.AddDays(-RetentionDays));
                }
            }
        }
        catch
        {
            // Evita fallos secundarios si el almacenamiento está en solo lectura o sin espacio
        }
    }

    private static void CleanupOldLogsLocked(DateTime cutoffDate)
    {
        foreach (string path in Directory.EnumerateFiles(_logsDir, "app_*.log"))
        {
            try
            {
                if (File.GetLastWriteTime(path) < cutoffDate)
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Ignora archivos bloqueados por otra instancia
            }
        }
    }

    private static string SanitizeField(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? "General"
            : value.Replace('\r', ' ').Replace('\n', ' ').Trim();

    private static string SanitizeMessage(string? value)
        => string.IsNullOrEmpty(value)
            ? string.Empty
            : value.Replace('\r', ' ').Replace('\n', ' ').Trim();
}
