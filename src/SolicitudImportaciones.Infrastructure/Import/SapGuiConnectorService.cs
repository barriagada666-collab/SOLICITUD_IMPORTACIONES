using System.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Infrastructure.Import;

/// <summary>
/// Conector zero-dependencias hacia SAP GUI / SAP PRD (192.168.3.87:3201) y cifrado local DPAPI de Windows
/// sin almacenar contraseñas SAP en texto plano en disco o repositorio.
/// </summary>
public sealed class SapGuiConnectorService : ISapConnectorService
{
    private static readonly string[] ShortcutCandidates =
    [
        @"C:\Program Files\SAP\FrontEnd\SAPGUI\sapshcut.exe",
        @"C:\Program Files (x86)\SAP\FrontEnd\SAPGUI\sapshcut.exe",
        @"C:\Program Files\SAP\FrontEnd\SAPgui\sapshcut.exe",
        @"C:\Program Files (x86)\SAP\FrontEnd\SAPgui\sapshcut.exe"
    ];

    public string? FindSapShortcutExecutable() => ShortcutCandidates.FirstOrDefault(File.Exists);

    public async Task<(bool Reachable, long LatencyMs, string DiagnosticMessage)> TestConnectionAsync(
        SapConnectionSettings config,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (string.IsNullOrWhiteSpace(config.ServidorAplicacion))
        {
            return (false, 0, "Debe especificar la IP o hostname del servidor de aplicación SAP.");
        }

        string host = config.ServidorAplicacion.Trim();
        int port = config.PuertoDispatcher;
        Stopwatch sw = Stopwatch.StartNew();
        using TcpClient client = new();
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(2500));

        try
        {
            await client.ConnectAsync(host, port, timeoutCts.Token).ConfigureAwait(false);
            sw.Stop();
            AppLogger.Metric("SapConnector", "TestTcp", sw.ElapsedMilliseconds, $"{host}:{port} OK");
            return (true, sw.ElapsedMilliseconds, $"Conectividad TCP verificada hacia {config.Descripcion} ({host}:{port}) en {sw.ElapsedMilliseconds} ms.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            sw.Stop();
            return (false, sw.ElapsedMilliseconds, "Prueba de conectividad SAP cancelada por el usuario.");
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            AppLogger.Warn("SapConnector", "TestTcpTimeout", $"Timeout TCP hacia {host}:{port} ({sw.ElapsedMilliseconds} ms).");
            return (false, sw.ElapsedMilliseconds, $"Tiempo de espera agotado hacia {host}:{port} (verifique red de planta o VPN corporativa).");
        }
        catch (Exception ex)
        {
            sw.Stop();
            AppLogger.Warn("SapConnector", "TestTcpFail", $"Fallo TCP hacia {host}:{port}: {ex.Message}");
            return (false, sw.ElapsedMilliseconds, $"No se pudo conectar a {host}:{port}: {ex.Message}");
        }
    }

    public bool TryLaunchSapGuiTransaction(SapConnectionSettings config, string? plainPassword, out string message)
    {
        ArgumentNullException.ThrowIfNull(config);
        string? exe = FindSapShortcutExecutable();
        if (string.IsNullOrWhiteSpace(exe))
        {
            message = "No se encontró 'sapshcut.exe' en C:\\Program Files\\SAP\\FrontEnd\\SAPGUI. Exporte P020 manualmente desde SAP GUI e impórtelo aquí.";
            return false;
        }

        if (!IsSafeSapParam(config.IdSistema) ||
            !IsSafeSapParam(config.Mandante) ||
            !IsSafeSapParam(config.UsuarioSap) ||
            !IsSafeSapParam(config.Idioma) ||
            !IsSafeSapParam(config.TransaccionStock))
        {
            message = "Los parámetros de conexión SAP contienen caracteres de control no válidos.";
            return false;
        }

        string effectivePwd = !string.IsNullOrEmpty(plainPassword)
            ? plainPassword
            : UnprotectSecret(config.PasswordEncryptedBase64);

        if (ContainsControlChars(effectivePwd))
        {
            message = "La contraseña SAP contiene caracteres de control no permitidos.";
            return false;
        }

        List<string> args =
        [
            $"-system={config.IdSistema.Trim()}",
            $"-client={config.Mandante.Trim()}",
            $"-user={config.UsuarioSap.Trim()}",
            $"-language={config.Idioma.Trim()}",
            $"-command=*{config.TransaccionStock.Trim()}",
            "-type=Transaction",
            "-maxgui"
        ];

        if (!string.IsNullOrEmpty(effectivePwd))
        {
            args.Add($"-pw={effectivePwd}");
        }

        try
        {
            ProcessStartInfo psi = new()
            {
                FileName = exe,
                UseShellExecute = false
            };
            foreach (string arg in args)
            {
                psi.ArgumentList.Add(arg);
            }

            using Process? proc = Process.Start(psi);
            if (proc is null)
            {
                AppLogger.Warn("SapConnector", "LaunchGui", $"Process.Start retornó null para {exe}.");
                message = "Windows no pudo iniciar sapshcut.exe.";
                return false;
            }

            AppLogger.Info("SapConnector", "LaunchGui", $"Transacción {config.TransaccionStock.Trim()} iniciada para sistema {config.IdSistema.Trim()}.");
            message = $"Transacción {config.TransaccionStock} iniciada en SAP GUI ({config.IdSistema} / {config.UsuarioSap}).";
            return true;
        }
        catch (Exception ex)
        {
            // No registrar Arguments ni contraseñas en logs ni en mensajes
            AppLogger.Error("SapConnector", "LaunchGui", $"No se pudo iniciar sapshcut.exe para sistema '{config.IdSistema}'.", ex);
            message = $"No se pudo iniciar SAP GUI: {ex.Message}";
            return false;
        }
    }

    public string ProtectSecret(string plainText)
    {
        if (string.IsNullOrEmpty(plainText) || !OperatingSystem.IsWindows())
        {
            return string.Empty;
        }

        return DpapiHelper.Protect(plainText);
    }

    public string UnprotectSecret(string encryptedBase64)
    {
        if (string.IsNullOrWhiteSpace(encryptedBase64) || !OperatingSystem.IsWindows())
        {
            return string.Empty;
        }

        return DpapiHelper.Unprotect(encryptedBase64);
    }

    private static bool ContainsControlChars(string? value)
        => !string.IsNullOrEmpty(value) && value.Any(c => char.IsControl(c));

    private static bool IsSafeSapParam(string? value)
        => !string.IsNullOrWhiteSpace(value) && !ContainsControlChars(value);

    [SupportedOSPlatform("windows")]
    private static class DpapiHelper
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct DataBlob
        {
            public int cbData;
            public nint pbData;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptProtectData(
            ref DataBlob pDataIn,
            string? szDataDescr,
            nint pOptionalEntropy,
            nint pvReserved,
            nint pPromptStruct,
            int dwFlags,
            ref DataBlob pDataOut);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptUnprotectData(
            ref DataBlob pDataIn,
            nint ppszDataDescr,
            nint pOptionalEntropy,
            nint pvReserved,
            nint pPromptStruct,
            int dwFlags,
            ref DataBlob pDataOut);

        [DllImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern nint LocalFree(nint hMem);

        public static string Protect(string plainText)
        {
            byte[] input = Encoding.UTF8.GetBytes(plainText);
            DataBlob inBlob = default;
            DataBlob outBlob = default;
            try
            {
                inBlob.cbData = input.Length;
                inBlob.pbData = Marshal.AllocHGlobal(input.Length);
                Marshal.Copy(input, 0, inBlob.pbData, input.Length);

                if (!CryptProtectData(ref inBlob, "CambiasoSAP", 0, 0, 0, 0, ref outBlob))
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }

                byte[] output = new byte[outBlob.cbData];
                Marshal.Copy(outBlob.pbData, output, 0, outBlob.cbData);
                return Convert.ToBase64String(output);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(input);
                if (inBlob.pbData != 0)
                {
                    ZeroUnmanaged(inBlob.pbData, inBlob.cbData);
                    Marshal.FreeHGlobal(inBlob.pbData);
                }

                if (outBlob.pbData != 0)
                {
                    ZeroUnmanaged(outBlob.pbData, outBlob.cbData);
                    LocalFree(outBlob.pbData);
                }
            }
        }

        public static string Unprotect(string encryptedBase64)
        {
            byte[]? input = null;
            byte[]? output = null;
            DataBlob inBlob = default;
            DataBlob outBlob = default;
            try
            {
                input = Convert.FromBase64String(encryptedBase64.Trim());
                inBlob.cbData = input.Length;
                inBlob.pbData = Marshal.AllocHGlobal(input.Length);
                Marshal.Copy(input, 0, inBlob.pbData, input.Length);

                if (!CryptUnprotectData(ref inBlob, 0, 0, 0, 0, 0, ref outBlob))
                {
                    AppLogger.Warn("SapConnector", "DpapiUnprotect", "No fue posible descifrar la credencial DPAPI local (usuario o equipo Windows distinto).");
                    return string.Empty;
                }

                output = new byte[outBlob.cbData];
                Marshal.Copy(outBlob.pbData, output, 0, outBlob.cbData);
                return Encoding.UTF8.GetString(output);
            }
            catch (FormatException)
            {
                AppLogger.Warn("SapConnector", "DpapiUnprotect", "Valor cifrado DPAPI en configuración no tiene formato Base64 válido.");
                return string.Empty;
            }
            finally
            {
                if (input is not null) CryptographicOperations.ZeroMemory(input);
                if (output is not null) CryptographicOperations.ZeroMemory(output);
                if (inBlob.pbData != 0)
                {
                    ZeroUnmanaged(inBlob.pbData, inBlob.cbData);
                    Marshal.FreeHGlobal(inBlob.pbData);
                }

                if (outBlob.pbData != 0)
                {
                    ZeroUnmanaged(outBlob.pbData, outBlob.cbData);
                    LocalFree(outBlob.pbData);
                }
            }
        }

        private static void ZeroUnmanaged(nint ptr, int length)
        {
            if (ptr != 0 && length > 0)
            {
                byte[] zeros = new byte[length];
                Marshal.Copy(zeros, 0, ptr, length);
            }
        }
    }
}
