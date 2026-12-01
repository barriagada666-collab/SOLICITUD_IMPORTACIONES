using System.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Domain.Entities;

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
        if (string.IsNullOrWhiteSpace(config.ServidorAplicacion))
        {
            return (false, 0, "Debe especificar la IP o hostname del servidor de aplicación SAP.");
        }

        int port = config.PuertoDispatcher;
        Stopwatch sw = Stopwatch.StartNew();
        using TcpClient client = new();
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(2500));

        try
        {
            await client.ConnectAsync(config.ServidorAplicacion.Trim(), port, timeoutCts.Token).ConfigureAwait(false);
            sw.Stop();
            return (true, sw.ElapsedMilliseconds, $"Conectividad TCP verificada hacia {config.Descripcion} ({config.ServidorAplicacion}:{port}) en {sw.ElapsedMilliseconds} ms.");
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            return (false, sw.ElapsedMilliseconds, $"Tiempo de espera agotado hacia {config.ServidorAplicacion}:{port} (verifique red de planta o VPN corporativa).");
        }
        catch (Exception ex)
        {
            sw.Stop();
            return (false, sw.ElapsedMilliseconds, $"No se pudo conectar a {config.ServidorAplicacion}:{port}: {ex.Message}");
        }
    }

    public bool TryLaunchSapGuiTransaction(SapConnectionSettings config, string? plainPassword, out string message)
    {
        string? exe = FindSapShortcutExecutable();
        if (string.IsNullOrWhiteSpace(exe))
        {
            message = "No se encontró 'sapshcut.exe' en C:\\Program Files\\SAP\\FrontEnd\\SAPGUI. Exporte P020 manualmente desde SAP GUI e impórtelo aquí.";
            return false;
        }

        string effectivePwd = !string.IsNullOrEmpty(plainPassword)
            ? plainPassword
            : UnprotectSecret(config.PasswordEncryptedBase64);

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

        ProcessStartInfo psi = new()
        {
            FileName = exe,
            Arguments = string.Join(" ", args.Select(QuoteArg)),
            UseShellExecute = false
        };
        Process.Start(psi);
        message = $"Transacción {config.TransaccionStock} iniciada en SAP GUI ({config.IdSistema} / {config.UsuarioSap}).";
        return true;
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

    private static string QuoteArg(string arg) =>
        arg.Contains(' ', StringComparison.Ordinal) ? $"\"{arg.Replace("\"", "\\\"", StringComparison.Ordinal)}\"" : arg;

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
                if (inBlob.pbData != 0) Marshal.FreeHGlobal(inBlob.pbData);
                if (outBlob.pbData != 0) LocalFree(outBlob.pbData);
            }
        }

        public static string Unprotect(string encryptedBase64)
        {
            try
            {
                byte[] input = Convert.FromBase64String(encryptedBase64.Trim());
                DataBlob inBlob = default;
                DataBlob outBlob = default;
                try
                {
                    inBlob.cbData = input.Length;
                    inBlob.pbData = Marshal.AllocHGlobal(input.Length);
                    Marshal.Copy(input, 0, inBlob.pbData, input.Length);

                    if (!CryptUnprotectData(ref inBlob, 0, 0, 0, 0, 0, ref outBlob))
                    {
                        return string.Empty;
                    }

                    byte[] output = new byte[outBlob.cbData];
                    Marshal.Copy(outBlob.pbData, output, 0, outBlob.cbData);
                    return Encoding.UTF8.GetString(output);
                }
                finally
                {
                    if (inBlob.pbData != 0) Marshal.FreeHGlobal(inBlob.pbData);
                    if (outBlob.pbData != 0) LocalFree(outBlob.pbData);
                }
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
