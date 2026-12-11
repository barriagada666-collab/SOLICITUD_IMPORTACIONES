using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SolicitudImportaciones.Infrastructure.Diagnostics;

/// <summary>Registrador estructurado de eventos, métricas críticas, advertencias y errores locales sin exponer credenciales.</summary>
public static class AppLogger
{
    private const int RetentionDays = 14;
    private static readonly Regex SensitiveValueRegex = new(
        """(?i)(?<key>\b(?:password|pwd|user\s*id|uid|token|access[_ -]?token|refresh[_ -]?token|client[_ -]?secret|secret|api[_ -]?key)\b\s*[=:]\s*)(?:"[^"]*"|'[^']*'|[^;,\s]+)""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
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

    public static string ErrorsDirectory
    {
        get
        {
            lock (Sync)
            {
                return Path.Combine(_logsDir, "Errors");
            }
        }
    }

    public static string GetErrorLogPath(string module, string operation, DateTime? localDate = null)
    {
        lock (Sync)
        {
            string day = (localDate ?? DateTime.Now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return Path.Combine(_logsDir, "Errors", day, $"{SanitizeFilePart(module)}_{SanitizeFilePart(operation)}.log");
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

    public static string? Error(string message, Exception? ex = null) => Write("ERROR", "Sistema", "Excepcion", message, ex);

    public static string? Error(string module, string operation, string message, Exception? ex = null) => Write("ERROR", module, operation, message, ex);

    private static string? Write(string level, string module, string operation, string message, Exception? ex)
    {
        lock (Sync)
        {
            DateTimeOffset now = DateTimeOffset.Now;
            string dayStamp = now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            string line = FormatEntry(now, level, module, operation, message, ex);

            Exception? primaryFailure = null;
            string? errorLogPath = null;
            try
            {
                AppendToDirectory(_logsDir, now, level, module, operation, line);
                if (string.Equals(level, "ERROR", StringComparison.Ordinal))
                {
                    errorLogPath = BuildErrorLogPath(_logsDir, now, module, operation);
                }
            }
            catch (Exception writeException)
            {
                primaryFailure = writeException;
            }

            if (primaryFailure is not null)
            {
                string fallbackDirectory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Cambiaso",
                    "SolicitudImportaciones",
                    "Logs");
                try
                {
                    if (!string.Equals(Path.GetFullPath(_logsDir), Path.GetFullPath(fallbackDirectory), StringComparison.OrdinalIgnoreCase))
                    {
                        AppendToDirectory(fallbackDirectory, now, level, module, operation, line);
                        if (string.Equals(level, "ERROR", StringComparison.Ordinal))
                        {
                            errorLogPath = BuildErrorLogPath(fallbackDirectory, now, module, operation);
                        }
                    }
                }
                catch (Exception fallbackException)
                {
                    Trace.TraceError($"No se pudo persistir el registro en '{_logsDir}' ni en '{fallbackDirectory}': {fallbackException}");
                }

                Trace.TraceError($"No se pudo persistir el registro en '{_logsDir}': {primaryFailure}");
            }

            if (!string.Equals(_lastCleanupDay, dayStamp, StringComparison.Ordinal))
            {
                _lastCleanupDay = dayStamp;
                try
                {
                    DateTime cutoffDate = now.LocalDateTime.Date.AddDays(-RetentionDays);
                    CleanupOldLogsLocked(_logsDir, cutoffDate);
                    string fallbackDirectory = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Cambiaso",
                        "SolicitudImportaciones",
                        "Logs");
                    if (!string.Equals(Path.GetFullPath(_logsDir), Path.GetFullPath(fallbackDirectory), StringComparison.OrdinalIgnoreCase))
                    {
                        CleanupOldLogsLocked(fallbackDirectory, cutoffDate);
                    }
                }
                catch (Exception cleanupException)
                {
                    Trace.TraceError($"No se pudo completar la rotación de registros antiguos: {cleanupException}");
                }
            }

            return errorLogPath;
        }
    }

    private static void AppendToDirectory(string logsDirectory, DateTimeOffset now, string level, string module, string operation, string line)
    {
        Directory.CreateDirectory(logsDirectory);
        string dayStamp = now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        File.AppendAllText(Path.Combine(logsDirectory, $"app_{dayStamp}.log"), line, Encoding.UTF8);

        if (string.Equals(level, "ERROR", StringComparison.Ordinal))
        {
            string dateDirectory = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string category = $"{SanitizeFilePart(module)}_{SanitizeFilePart(operation)}";
            string errorDirectory = Path.Combine(logsDirectory, "Errors", dateDirectory);
            Directory.CreateDirectory(errorDirectory);
            File.AppendAllText(Path.Combine(errorDirectory, $"{category}.log"), line, Encoding.UTF8);
        }
    }

    private static string BuildErrorLogPath(string logsDirectory, DateTimeOffset now, string module, string operation)
    {
        string dateDirectory = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string category = $"{SanitizeFilePart(module)}_{SanitizeFilePart(operation)}";
        return Path.Combine(logsDirectory, "Errors", dateDirectory, $"{category}.log");
    }

    private static string FormatEntry(DateTimeOffset now, string level, string module, string operation, string message, Exception? ex)
    {
        StringBuilder sb = new();
        sb.Append(now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture));
        sb.Append(" [").Append(level).Append("] ");
        sb.Append('[').Append(SanitizeField(RedactSensitiveData(module))).Append('/').Append(SanitizeField(RedactSensitiveData(operation))).Append("] ");
        sb.AppendLine(SanitizeMessage(RedactSensitiveData(message)));
        if (ex is not null)
        {
            sb.AppendLine(RedactSensitiveData(ex.ToString()));
        }

        return sb.ToString();
    }

    private static void CleanupOldLogsLocked(string logsDirectory, DateTime cutoffDate)
    {
        if (!Directory.Exists(logsDirectory))
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(logsDirectory, "app_*.log"))
        {
            if (File.GetLastWriteTime(path) < cutoffDate)
            {
                File.Delete(path);
            }
        }

        string errorsRoot = Path.Combine(logsDirectory, "Errors");
        if (!Directory.Exists(errorsRoot))
        {
            return;
        }

        foreach (string directory in Directory.EnumerateDirectories(errorsRoot))
        {
            string folderName = Path.GetFileName(directory);
            if (DateTime.TryParseExact(folderName, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime logDate) &&
                logDate.Date < cutoffDate.Date)
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static string SanitizeFilePart(string? value)
    {
        string safe = new((value ?? string.Empty)
            .Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_')
            .Take(80)
            .ToArray());
        safe = safe.Trim('_');
        return string.IsNullOrWhiteSpace(safe) ? "General" : safe;
    }

    private static string SanitizeField(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? "General"
            : value.Replace('\r', ' ').Replace('\n', ' ').Trim();

    private static string SanitizeMessage(string? value)
        => string.IsNullOrEmpty(value)
            ? string.Empty
            : value.Replace('\r', ' ').Replace('\n', ' ').Trim();

    private static string RedactSensitiveData(string? value)
        => string.IsNullOrEmpty(value)
            ? string.Empty
            : SensitiveValueRegex.Replace(value, "${key}<redacted>");
}
