using System.Text.Json;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Infrastructure.Configuration;

/// <summary>Almacén de configuración JSON compatible con modo instalado y modo portable (portable.flag).</summary>
public sealed class AppSettingsStore : IAppSettingsStore
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    private readonly string _baseDir;

    public bool IsPortableMode { get; }
    public string SettingsFilePath { get; }
    public string DefaultDatabasePath { get; }
    public string LogsDirectory { get; }

    public AppSettingsStore(string? customSettingsPath = null)
        : this(customSettingsPath, AppContext.BaseDirectory)
    {
    }

    internal AppSettingsStore(string? customSettingsPath, string applicationDirectory)
    {
        string exeDir = Path.GetFullPath(applicationDirectory);
        if (!string.IsNullOrWhiteSpace(customSettingsPath))
        {
            SettingsFilePath = Path.GetFullPath(customSettingsPath);
            _baseDir = Path.GetDirectoryName(SettingsFilePath) ?? AppContext.BaseDirectory;
            IsPortableMode = File.Exists(Path.Combine(_baseDir, "portable.flag")) ||
                             File.Exists(Path.Combine(exeDir, "portable.flag"));
            DefaultDatabasePath = Path.Combine(_baseDir, "solicitud_importaciones.db");
            LogsDirectory = Path.Combine(_baseDir, "Logs");
            return;
        }

        IsPortableMode = File.Exists(Path.Combine(exeDir, "portable.flag"));
        if (IsPortableMode)
        {
            _baseDir = exeDir;
            SettingsFilePath = Path.Combine(exeDir, "Config", "appsettings.json");
            DefaultDatabasePath = Path.Combine(exeDir, "Data", "solicitud_importaciones.db");
            LogsDirectory = Path.Combine(exeDir, "Logs");
        }
        else
        {
            _baseDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Cambiaso",
                "SolicitudImportaciones");
            SettingsFilePath = Path.Combine(_baseDir, "appsettings.json");
            DefaultDatabasePath = Path.Combine(_baseDir, "solicitud_importaciones.db");
            LogsDirectory = Path.Combine(exeDir, "Logs");
        }
    }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                string json = File.ReadAllText(SettingsFilePath);
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts);
                if (loaded is not null)
                {
                    if (string.IsNullOrWhiteSpace(loaded.DatabasePath))
                    {
                        loaded.DatabasePath = DefaultDatabasePath;
                    }

                    return loaded;
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn("Config", "Load", $"Archivo de configuración ilegible en '{SettingsFilePath}'; usando valores predeterminados ({ex.Message}).");
        }

        return new AppSettings { DatabasePath = DefaultDatabasePath };
    }

    public void Save(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.DatabasePath))
        {
            settings.DatabasePath = DefaultDatabasePath;
        }

        string? dir = Path.GetDirectoryName(SettingsFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string json = JsonSerializer.Serialize(settings, JsonOpts);
        File.WriteAllText(SettingsFilePath, json);
    }
}
