using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ExcelDataReader;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Services;

namespace SolicitudImportaciones.Infrastructure.Import;

/// <summary>
/// Lector zero-dependencias para planillas SAP P020 / ZMM_PAP en formatos .xls (BIFF8), .xlsx y .csv.
/// Soporta tanto el formato histórico P020 (Sel/Código/Material/Stk.Min/Stk.Máx/Stk.Libre/Cantidad)
/// como exportaciones tabulares directas de SAP ALV (Material/Cod.Prov./Texto breve/Stock mín./Libre util.)
/// y CSV RFC-4180 con comillas y codificación UTF-8 / Windows-1252.
/// </summary>
public sealed partial class SapStockExcelReader : ISapImportService
{
    [GeneratedRegex(@"FECHA\s*:\s*([^\s;]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RegexFecha();

    [GeneratedRegex(@"HORA\s*:\s*([0-9]{1,2}:[0-9]{2}(?::[0-9]{2})?)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RegexHora();

    [GeneratedRegex(@"USUARIO\s*:\s*([^\s;]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RegexUsuario();

    static SapStockExcelReader()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public Task<SapImportPreview> ParseSapFileAsync(string filePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            throw new FileNotFoundException("No se encontró el archivo de consulta SAP.", filePath);
        }

        return Task.Run(() => ParseInternal(filePath, ct), ct);
    }

    private static SapImportPreview ParseInternal(string filePath, CancellationToken ct)
    {
        SapImportPreview preview = new() { RutaArchivo = filePath };
        string ext = Path.GetExtension(filePath);

        if (ext.Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            ParseCsv(filePath, preview, ct);
            return preview;
        }

        using FileStream stream = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using IExcelDataReader reader = ExcelReaderFactory.CreateReader(stream);

        List<object?[]> rows = [];
        while (reader.Read())
        {
            ct.ThrowIfCancellationRequested();
            object?[] row = new object?[reader.FieldCount];
            for (int c = 0; c < reader.FieldCount; c++)
            {
                row[c] = reader.GetValue(c);
            }

            rows.Add(row);
        }

        ExtractMetadataAndRows(rows, preview);
        return preview;
    }

    private static void ParseCsv(string filePath, SapImportPreview preview, CancellationToken ct)
    {
        byte[] rawBytes;
        using (FileStream fs = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            using MemoryStream ms = new();
            fs.CopyTo(ms);
            rawBytes = ms.ToArray();
        }

        string text = DecodeCsvText(rawBytes);
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        char detectedSep = DetectCsvDelimiter(lines);

        List<object?[]> rows = [];
        foreach (string line in lines)
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(line))
            {
                rows.Add([]);
                continue;
            }

            List<string> fields = SplitCsvLineRfc4180(line, detectedSep);
            rows.Add([.. fields.Select(s => (object?)s.Trim())]);
        }

        ExtractMetadataAndRows(rows, preview);
    }

    private static string DecodeCsvText(byte[] rawBytes)
    {
        if (rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(rawBytes, 3, rawBytes.Length - 3);
        }

        try
        {
            UTF8Encoding strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            return strictUtf8.GetString(rawBytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.GetEncoding(1252).GetString(rawBytes);
        }
    }

    private static char DetectCsvDelimiter(string[] lines)
    {
        int semicolons = 0;
        int commas = 0;
        int tabs = 0;
        foreach (string line in lines.Take(10))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            bool inQuotes = false;
            foreach (char ch in line)
            {
                if (ch == '"') inQuotes = !inQuotes;
                else if (!inQuotes)
                {
                    if (ch == ';') semicolons++;
                    else if (ch == ',') commas++;
                    else if (ch == '\t') tabs++;
                }
            }
        }

        if (tabs > semicolons && tabs > commas) return '\t';
        return semicolons >= commas ? ';' : ',';
    }

    private static List<string> SplitCsvLineRfc4180(string line, char delimiter)
    {
        List<string> fields = [];
        StringBuilder current = new();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == delimiter && !inQuotes)
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        fields.Add(current.ToString());
        return fields;
    }

    private static void ExtractMetadataAndRows(List<object?[]> rows, SapImportPreview preview)
    {
        // Metadatos en primeras filas (soporta etiqueta+valor en misma celda o en celda adyacente derecha)
        for (int r = 0; r < Math.Min(8, rows.Count); r++)
        {
            object?[] row = rows[r];
            for (int c = 0; c < row.Length; c++)
            {
                string txt = row[c]?.ToString()?.Trim() ?? string.Empty;
                if (string.IsNullOrEmpty(txt))
                {
                    continue;
                }

                string nextTxt = c + 1 < row.Length ? (row[c + 1]?.ToString()?.Trim() ?? string.Empty) : string.Empty;
                string combined = txt.EndsWith(':') && !string.IsNullOrEmpty(nextTxt) ? $"{txt} {nextTxt}" : txt;

                Match mf = RegexFecha().Match(combined);
                if (mf.Success)
                {
                    preview.FechaConsulta = DomainNormalizer.ParseLegacyDate(mf.Groups[1].Value, preview.FechaConsulta);
                }

                Match mh = RegexHora().Match(combined);
                if (mh.Success && TimeOnly.TryParse(mh.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly hora))
                {
                    preview.HoraConsulta = hora;
                }

                Match mu = RegexUsuario().Match(combined);
                if (mu.Success)
                {
                    preview.UsuarioSap = mu.Groups[1].Value.Trim();
                }

                // Etiquetas en celda separada sin ':' (ej. "Usuario SAP" -> "USUARIO.PE", "Fecha" -> "06.12.2026")
                if (!string.IsNullOrEmpty(nextTxt) && !nextTxt.EndsWith(':'))
                {
                    string cleanLabel = txt.TrimEnd(':').Trim();
                    if (cleanLabel.Equals("USUARIO SAP", StringComparison.OrdinalIgnoreCase) ||
                        cleanLabel.Equals("USUARIO", StringComparison.OrdinalIgnoreCase))
                    {
                        preview.UsuarioSap = nextTxt;
                    }
                    else if (cleanLabel.Equals("FECHA", StringComparison.OrdinalIgnoreCase) ||
                             cleanLabel.Equals("FECHA CONSULTA", StringComparison.OrdinalIgnoreCase))
                    {
                        preview.FechaConsulta = DomainNormalizer.ParseLegacyDate(nextTxt, preview.FechaConsulta);
                    }
                    else if ((cleanLabel.Equals("HORA", StringComparison.OrdinalIgnoreCase) ||
                              cleanLabel.Equals("HORA CONSULTA", StringComparison.OrdinalIgnoreCase)) &&
                             TimeOnly.TryParse(nextTxt, CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly horaAdj))
                    {
                        preview.HoraConsulta = horaAdj;
                    }
                }
            }
        }

        int headerIdx = -1;
        int colSap = -1;
        int colProv = -1;
        int colDesc = -1;
        int colMin = -1;
        int colMax = -1;
        int colLib = -1;
        int colSol = -1;
        int colObs = -1;

        for (int r = 0; r < Math.Min(15, rows.Count); r++)
        {
            object?[] row = rows[r];
            string[] headers = row.Select(v => v?.ToString()?.Trim().ToLowerInvariant() ?? string.Empty).ToArray();
            bool hasExplicitCodigo = headers.Any(h =>
                !h.Contains("prov", StringComparison.Ordinal) &&
                (h.Contains("código", StringComparison.Ordinal) ||
                 h == "codigo" ||
                 h.Contains("cod_sap", StringComparison.Ordinal) ||
                 h.Contains("cod. sap", StringComparison.Ordinal)));

            int candSap = -1;
            int candProv = -1;
            int candDesc = -1;
            int candMin = -1;
            int candMax = -1;
            int candLib = -1;
            int candSol = -1;
            int candObs = -1;

            for (int c = 0; c < headers.Length; c++)
            {
                string h = headers[c];
                if (string.IsNullOrEmpty(h))
                {
                    continue;
                }

                if (h.Contains("prov", StringComparison.Ordinal))
                {
                    candProv = c;
                }
                else if (h.Contains("código", StringComparison.Ordinal) ||
                         h == "codigo" ||
                         h.Contains("cod_sap", StringComparison.Ordinal) ||
                         h.Contains("cod. sap", StringComparison.Ordinal) ||
                         (!hasExplicitCodigo && h == "material"))
                {
                    candSap = c;
                }
                else if (h.Contains("texto breve", StringComparison.Ordinal) ||
                         h.Contains("descrip", StringComparison.Ordinal) ||
                         (hasExplicitCodigo && h.Contains("material", StringComparison.Ordinal)))
                {
                    candDesc = c;
                }
                else if (h.Contains("min", StringComparison.Ordinal) || h.Contains("mín", StringComparison.Ordinal))
                {
                    candMin = c;
                }
                else if (h.Contains("max", StringComparison.Ordinal) || h.Contains("máx", StringComparison.Ordinal))
                {
                    candMax = c;
                }
                else if (h.Contains("libre", StringComparison.Ordinal) || h.Contains("actual", StringComparison.Ordinal))
                {
                    candLib = c;
                }
                else if (h.Contains("cant", StringComparison.Ordinal) || h.Contains("solic", StringComparison.Ordinal))
                {
                    candSol = c;
                }
                else if (h.Contains("obs", StringComparison.Ordinal) || h.Contains("nota", StringComparison.Ordinal))
                {
                    candObs = c;
                }
            }

            if (candSap >= 0 && (candDesc >= 0 || candLib >= 0 || candMin >= 0))
            {
                headerIdx = r;
                colSap = candSap;
                colProv = candProv;
                colDesc = candDesc;
                colMin = candMin;
                colMax = candMax;
                colLib = candLib;
                colSol = candSol;
                colObs = candObs;
                break;
            }
        }

        // Compatibilidad fallback con plantilla legacy fija si no hubo cabecera reconocible
        int startRow = headerIdx >= 0 ? headerIdx + 1 : 7;
        if (headerIdx < 0)
        {
            colSap = 2; colDesc = 3; colMin = 5; colMax = 6; colLib = 7; colSol = 8;
            preview.Advertencias.Add("No se reconoció fila de cabeceras; se aplicó el diseño posicional histórico P020.");
        }

        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        int duplicatesIgnored = 0;
        for (int r = startRow; r < rows.Count; r++)
        {
            object?[] row = rows[r];
            string sap = GetCellStr(row, colSap);
            if (string.IsNullOrWhiteSpace(sap))
            {
                continue;
            }

            if (!seen.Add(sap))
            {
                duplicatesIgnored++;
                continue;
            }

            preview.Filas.Add(new ItemConsultaStock
            {
                CodSap = sap,
                CodProveedor = colProv >= 0 ? GetCellStr(row, colProv) : string.Empty,
                Descripcion = colDesc >= 0 ? GetCellStr(row, colDesc) : string.Empty,
                StockMinimo = colMin >= 0 ? DomainNormalizer.ParseFlexibleDecimal(GetCellObj(row, colMin)) : 0m,
                StockMaximo = colMax >= 0 ? DomainNormalizer.ParseFlexibleDecimal(GetCellObj(row, colMax)) : 0m,
                StockLibre = colLib >= 0 ? DomainNormalizer.ParseFlexibleDecimal(GetCellObj(row, colLib)) : 0m,
                CantidadSolicitar = colSol >= 0 ? DomainNormalizer.ParseFlexibleDecimal(GetCellObj(row, colSol)) : 0m,
                Observacion = colObs >= 0 ? GetCellStr(row, colObs) : string.Empty
            });
        }

        if (duplicatesIgnored > 0)
        {
            preview.Advertencias.Add($"Se omitieron {duplicatesIgnored} códigos SAP duplicados dentro de la misma planilla.");
        }

        if (preview.Filas.Count == 0)
        {
            preview.Advertencias.Add("No se encontraron registros válidos de repuestos bajo la cabecera esperada.");
        }
    }

    private static object? GetCellObj(object?[] row, int idx) => idx >= 0 && idx < row.Length ? row[idx] : null;

    private static string GetCellStr(object?[] row, int idx) => GetCellObj(row, idx)?.ToString()?.Trim() ?? string.Empty;
}
