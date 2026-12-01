using System.Globalization;
using System.Text;

namespace SolicitudImportaciones.Infrastructure.Diagnostics;

/// <summary>Registrador ligero de eventos y errores locales sin dependencias externas.</summary>
public static class AppLogger
{
    private static readonly Lock Sync = new();
    private static string _logsDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Cambiaso",
        "SolicitudImportaciones",
        "Logs");

    public static void ConfigureDirectory(string logsDirectory)
    {
        if (!string.IsNullOrWhiteSpace(logsDirectory))
        {
            _logsDir = logsDirectory;
        }
    }

    public static void Info(string message) => Write("INFO", message, null);

    public static void Error(string message, Exception? ex = null) => Write("ERROR", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(_logsDir);
                string file = Path.Combine(_logsDir, $"app_{DateTime.Now:yyyyMMdd}.log");
                StringBuilder sb = new();
                sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
                sb.Append(" [").Append(level).Append("] ").AppendLine(message);
                if (ex is not null)
                {
                    sb.AppendLine(ex.ToString());
                }

                File.AppendAllText(file, sb.ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // Evita fallos secundarios si el almacenamiento está en solo lectura
        }
    }
}
