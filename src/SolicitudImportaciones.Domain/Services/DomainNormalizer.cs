using System.Globalization;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Domain.Services;

/// <summary>Utilidades puras de normalización de datos legacy, fechas, correlativos y enumeraciones.</summary>
public static class DomainNormalizer
{
    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd",
        "dd-MM-yyyy",
        "dd/MM/yyyy",
        "MM/dd/yyyy",
        "dd.MM.yyyy",
        "yyyy-MM-dd HH:mm:ss",
        "dd-MM-yyyy HH:mm:ss",
        "MM/dd/yyyy HH:mm:ss",
        "dd/MM/yyyy HH:mm:ss",
        "yyyy-MM-ddTHH:mm:ss",
        "O"
    ];

    /// <summary>Extrae la parte numérica final de un identificador de pedido (e.g. "PE-111444" -> 111444).</summary>
    public static int ExtractNumericOrderSuffix(string? idPedido)
    {
        if (string.IsNullOrWhiteSpace(idPedido))
        {
            return 0;
        }

        string trimmed = idPedido.Trim();
        int dashIdx = trimmed.IndexOf('-', StringComparison.Ordinal);
        string part = dashIdx >= 0 ? trimmed[(dashIdx + 1)..] : trimmed;
        return int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num) ? num : 0;
    }

    /// <summary>Genera el siguiente correlativo numérico seguro para evitar el bug lexicográfico de VBA.</summary>
    public static string BuildNextOrderId(PlantaCodigo planta, IEnumerable<string> existingIds)
    {
        List<int> nums = [.. existingIds
            .Select(ExtractNumericOrderSuffix)
            .Where(n => n > 0)
            .Distinct()
            .Order()];

        int max = 0;
        if (nums.Count > 0)
        {
            int candidate = nums[^1];
            // Excluye outliers históricos aislados de 7+ cifras (ej. "PE-1111397" vs "PE-111444"),
            // pero permite avanzar normalmente si la serie operativa alcanza >= 1.000.000.
            while (nums.Count >= 2 && candidate >= 1_000_000 && candidate - nums[^2] > 100_000)
            {
                nums.RemoveAt(nums.Count - 1);
                candidate = nums[^1];
            }

            max = nums.Count == 1 && candidate >= 1_000_000 ? 0 : candidate;
        }

        return $"{planta}-{max + 1}";
    }

    /// <summary>Normaliza fechas heterogéneas encontradas en BDPañol.mdb y planillas SAP.</summary>
    public static DateOnly ParseLegacyDate(object? raw, DateOnly? fallback = null)
    {
        if (raw is DateTime dt)
        {
            return dt.Year < 1950 ? fallback ?? DateOnly.FromDateTime(DateTime.Today) : DateOnly.FromDateTime(dt);
        }

        if (raw is DateOnly dOnly)
        {
            return dOnly;
        }

        string? text = raw?.ToString()?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return fallback ?? DateOnly.FromDateTime(DateTime.Today);
        }

        if (DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out DateTime exact))
        {
            return exact.Year < 1950 ? fallback ?? DateOnly.FromDateTime(DateTime.Today) : DateOnly.FromDateTime(exact);
        }

        if (DateTime.TryParse(text, CultureInfo.GetCultureInfo("es-CL"), DateTimeStyles.AllowWhiteSpaces, out DateTime esCl))
        {
            return esCl.Year < 1950 ? fallback ?? DateOnly.FromDateTime(DateTime.Today) : DateOnly.FromDateTime(esCl);
        }

        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out DateTime inv))
        {
            return inv.Year < 1950 ? fallback ?? DateOnly.FromDateTime(DateTime.Today) : DateOnly.FromDateTime(inv);
        }

        return fallback ?? DateOnly.FromDateTime(DateTime.Today);
    }

    /// <summary>Limpia el artefacto histórico "0:00:00" y fechas nulas 1899-12-30 de Access en N° Pedido SAP.</summary>
    public static string CleanLegacySapOrder(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string clean = raw.Trim();
        if (clean is "0:00:00" or "00:00:00"
            || clean.StartsWith("1899-12-30", StringComparison.Ordinal)
            || clean.StartsWith("12/30/1899", StringComparison.Ordinal)
            || clean.StartsWith("30-12-1899", StringComparison.Ordinal)
            || clean.StartsWith("30/12/1899", StringComparison.Ordinal))
        {
            return string.Empty;
        }

        return clean;
    }

    /// <summary>Detecta y corrige el intercambio histórico 2013-2019 donde Total_pesos=1 y USD_CLP contenía el total en pesos.</summary>
    public static (decimal TasaDkkUsd, decimal TasaUsdEuro, decimal TasaClp, decimal TotalPesos, bool SwappedLegacy)
        NormalizeLegacyOrderRates(decimal total, decimal rawDkkUsd, decimal rawUsdEuro, decimal rawUsdClp, decimal rawTotalPesos)
    {
        if (Math.Abs(rawTotalPesos - 1m) < 0.001m
            && rawUsdEuro > 50m
            && total > 0m
            && (rawUsdClp > 10_000m || rawUsdClp >= rawUsdEuro * total * 0.5m))
        {
            return (rawDkkUsd, 0m, rawUsdEuro, rawUsdClp, true);
        }

        return (rawDkkUsd, rawUsdEuro, rawUsdClp, rawTotalPesos, false);
    }

    /// <summary>Convierte texto libre de planta a enum <see cref="PlantaCodigo"/>.</summary>
    public static PlantaCodigo ParsePlanta(string? raw, string? idPedidoHint = null)
    {
        string text = (raw ?? string.Empty).Trim().ToUpperInvariant();
        if (text == "TE" || (string.IsNullOrEmpty(text) && (idPedidoHint ?? string.Empty).StartsWith("TE-", StringComparison.OrdinalIgnoreCase)))
        {
            return PlantaCodigo.TE;
        }

        return PlantaCodigo.PE;
    }

    /// <summary>Convierte texto libre de trámite a <see cref="TipoTramite"/>.</summary>
    public static TipoTramite ParseTramite(string? raw)
    {
        string text = (raw ?? string.Empty).Trim().ToUpperInvariant();
        if (text.Contains("URGENTE", StringComparison.Ordinal))
        {
            return TipoTramite.InstalacionInmediataUrgente;
        }

        if (text.Contains("INMEDIATA", StringComparison.Ordinal))
        {
            return TipoTramite.InstalacionInmediata;
        }

        return TipoTramite.Repuesto;
    }

    /// <summary>Formato oficial para impresión en plantillas y UI.</summary>
    public static string ToDisplayText(TipoTramite tramite) => tramite switch
    {
        TipoTramite.Repuesto => "REPUESTO",
        TipoTramite.InstalacionInmediata => "INSTALACION INMEDIATA",
        TipoTramite.InstalacionInmediataUrgente => "INSTALACION INMEDIATA URGENTE",
        _ => "REPUESTO"
    };

    /// <summary>Convierte estado de pedido legacy a <see cref="EstadoPedido"/>.</summary>
    public static EstadoPedido ParseEstadoPedido(string? raw)
    {
        string text = (raw ?? string.Empty).Trim().ToLowerInvariant();
        return text switch
        {
            "anulado" => EstadoPedido.Anulado,
            "completado" or "recibido" => EstadoPedido.Completado,
            "pendiente" => EstadoPedido.Pendiente,
            _ => EstadoPedido.Activo
        };
    }

    /// <summary>Convierte estado de recepción legacy a <see cref="EstadoRecepcion"/>.</summary>
    public static EstadoRecepcion ParseEstadoRecepcion(string? raw)
    {
        string text = (raw ?? string.Empty).Trim().ToLowerInvariant();
        return text switch
        {
            "recibido" => EstadoRecepcion.Recibido,
            "parcial" => EstadoRecepcion.Parcial,
            "anulado" => EstadoRecepcion.Anulado,
            _ => EstadoRecepcion.Pendiente
        };
    }

    /// <summary>Convierte código de moneda legacy a <see cref="MonedaCodigo"/>.</summary>
    public static MonedaCodigo ParseMoneda(string? raw)
    {
        string text = (raw ?? string.Empty).Trim().ToUpperInvariant();
        return text switch
        {
            "USD" or "DOLAR" or "DÓLAR" => MonedaCodigo.USD,
            "DKK" or "CORONA" => MonedaCodigo.DKK,
            "LIBRAS" or "LIBRA" or "GBP" => MonedaCodigo.LIBRAS,
            "YEN" or "JPY" => MonedaCodigo.YEN,
            "CLP" or "PESO" or "PESOS" => MonedaCodigo.CLP,
            _ => MonedaCodigo.EURO
        };
    }

    /// <summary>Parsea decimal tolerando separador coma/punto según formato SAP/Access.</summary>
    public static decimal ParseFlexibleDecimal(object? raw)
    {
        if (raw is null || raw == DBNull.Value)
        {
            return 0m;
        }

        if (raw is decimal d) return d;
        if (raw is double dbl) return double.IsNaN(dbl) || double.IsInfinity(dbl) ? 0m : Convert.ToDecimal(dbl);
        if (raw is float flt) return float.IsNaN(flt) || float.IsInfinity(flt) ? 0m : Convert.ToDecimal(flt);
        if (raw is int i) return i;
        if (raw is long l) return l;

        string s = raw.ToString()?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(s))
        {
            return 0m;
        }

        if (s.Contains(',', StringComparison.Ordinal) && s.Contains('.', StringComparison.Ordinal))
        {
            int lastComma = s.LastIndexOf(',');
            int lastDot = s.LastIndexOf('.');
            if (lastComma > lastDot)
            {
                s = s.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.');
            }
            else
            {
                s = s.Replace(",", string.Empty, StringComparison.Ordinal);
            }
        }
        else if (s.Contains(',', StringComparison.Ordinal))
        {
            s = s.Replace(',', '.');
        }

        return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal parsed) ? parsed : 0m;
    }

    /// <summary>Compone el texto de remitentes (DE) usando gerente y sub-gerente de planta con sus cargos.</summary>
    public static string BuildDefaultDeRemitentes(PlantaConfiguracion plantaConfig)
    {
        ArgumentNullException.ThrowIfNull(plantaConfig);
        static string FormatSigner(string name, string role)
        {
            string n = (name ?? string.Empty).Trim();
            string r = (role ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(n)) return r;
            return string.IsNullOrEmpty(r) ? n : $"{n} ({r})";
        }

        string line1 = FormatSigner(plantaConfig.GerentePlanta, plantaConfig.CargoGerente);
        string line2 = FormatSigner(plantaConfig.SubGerenteMantencion, plantaConfig.CargoSubGerente);
        return string.Join("\n", new[] { line1, line2 }.Where(x => !string.IsNullOrWhiteSpace(x)));
    }

    /// <summary>Resuelve remitentes (DE) y destinatarios (PARA / CC) aplicando personalización del pedido o valores de planta.</summary>
    public static (string De, string Para, string Cc) ResolveOrderParties(PedidoImportacion pedido, PlantaConfiguracion plantaConfig)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(plantaConfig);

        string defDe = BuildDefaultDeRemitentes(plantaConfig);
        bool hasCustomHeader = !string.IsNullOrWhiteSpace(pedido.DeRemitentes) || !string.IsNullOrWhiteSpace(pedido.ParaDestinatario);
        string de = string.IsNullOrWhiteSpace(pedido.DeRemitentes) ? defDe : pedido.DeRemitentes.Trim().Replace("\r\n", "\n", StringComparison.Ordinal);
        string para = string.IsNullOrWhiteSpace(pedido.ParaDestinatario) && string.IsNullOrWhiteSpace(pedido.DeRemitentes)
            ? plantaConfig.DestinatarioPara.Trim()
            : pedido.ParaDestinatario.Trim();
        string cc = hasCustomHeader || !string.IsNullOrWhiteSpace(pedido.CcDestinatario)
            ? pedido.CcDestinatario.Trim()
            : plantaConfig.DestinatarioCc.Trim();

        return (de, para, cc);
    }

    /// <summary>Formatea el asunto de solicitud evitando duplicar el prefijo estándar.</summary>
    public static string FormatAsuntoExport(string? asuntoProveedor)
    {
        string clean = (asuntoProveedor ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(clean))
        {
            return "Solicitud de importación repuestos";
        }

        return clean.StartsWith("Solicitud", StringComparison.OrdinalIgnoreCase)
            ? clean
            : $"Solicitud de importación repuestos {clean}";
    }
}
