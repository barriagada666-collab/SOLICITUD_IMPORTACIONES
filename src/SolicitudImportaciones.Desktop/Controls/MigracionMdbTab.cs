using System.Globalization;
using System.Text;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Módulo 6: Auditoría previa y migración integral desde Microsoft Access BDPañol.mdb hacia SQLite WAL v3.</summary>
public sealed class MigracionMdbTab : TabControlBase
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly IAppSettingsStore _settingsStore;
    private readonly AppSettings _settings;

    private readonly TextBox _txtMdbPath;
    private readonly TextBox _txtLog;
    private readonly DoubleBufferedDataGridView _gridConteos;
    private readonly DoubleBufferedDataGridView _gridHistorial;

    private readonly Button _btnExplorar;
    private readonly Button _btnAuditar;
    private readonly Button _btnMigrar;
    private readonly Button _btnRefrescar;

    public MigracionMdbTab(ImportacionesAppService app, AuthSessionService session, IAppSettingsStore settingsStore, AppSettings settings)
    {
        _app = app;
        _session = session;
        _settingsStore = settingsStore;
        _settings = settings;

        TableLayoutPanel root = new() { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

        // 1. Ruta Access + acciones
        Panel topCard = AppTheme.CreateCard("ORIGEN MICROSOFT ACCESS (BDPañol.mdb) -> SQLite WAL");
        topCard.Dock = DockStyle.Fill;
        topCard.AutoSize = true;
        topCard.Margin = new Padding(0, 0, 0, 8);

        FlowLayoutPanel f1 = new() { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        f1.Controls.Add(new Label { Text = "Archivo MDB :", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(0, 7, 6, 0) });
        _txtMdbPath = AppTheme.CreateTextBox(360);
        _txtMdbPath.Text = _settings.UltimoMdbPath;
        f1.Controls.Add(_txtMdbPath);

        _btnExplorar = AppTheme.CreateButton("Explorar MDB", IconKind.Folder, ButtonVariant.Secondary, (_, _) => RunSafe(BrowseMdbAsync, _btnExplorar), "Selecciona el archivo BDPañol.mdb o .accdb", ToolTipControl);
        _btnAuditar = AppTheme.CreateButton("Auditar BD", IconKind.Audit, ButtonVariant.Primary, (_, _) => RunSafe(AuditMdbAsync, _btnAuditar), "Analiza las 14 tablas y anomalías históricas sin modificar SQLite", ToolTipControl);
        _btnMigrar = AppTheme.CreateButton("Migrar SQLite WAL", IconKind.Import, ButtonVariant.Success, (_, _) => RunSafe(MigrateMdbAsync, _btnMigrar), "Ejecuta la migración completa con limpieza automática de anomalías", ToolTipControl);
        _btnRefrescar = AppTheme.CreateButton("Historial", IconKind.Refresh, ButtonVariant.Secondary, (_, _) => RunSafe(LoadHistoryAsync, _btnRefrescar), "Actualiza el historial de importaciones", ToolTipControl);
        f1.Controls.AddRange([_btnExplorar, _btnAuditar, _btnMigrar, _btnRefrescar]);
        topCard.Controls.Add(f1);
        f1.BringToFront();

        // 2. Diagnóstico + Conteos de tablas
        TableLayoutPanel mid = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 8) };
        mid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        mid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));

        Panel cntCard = AppTheme.CreateCard("CONTEO POR TABLA EN BDPañol.mdb");
        cntCard.Dock = DockStyle.Fill;
        cntCard.Padding = new Padding(6);
        _gridConteos = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_gridConteos, readOnly: true);
        _gridConteos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Tabla", HeaderText = "Tabla Access", Width = 190 });
        _gridConteos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Filas", HeaderText = "Registros", Width = 95 });
        cntCard.Controls.Add(_gridConteos);
        _gridConteos.BringToFront();

        Panel logCard = AppTheme.CreateCard("INFORME DE AUDITORÍA Y RESULTADO DE MIGRACIÓN");
        logCard.Dock = DockStyle.Fill;
        logCard.Padding = new Padding(6);
        _txtLog = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = AppTheme.FontMono,
            BackColor = AppTheme.GridAltRow,
            BorderStyle = BorderStyle.FixedSingle,
            Text = "Presione 'Auditar BD Access' para inspeccionar BDPañol.mdb (solo lectura), o 'Migrar hacia SQLite WAL' para importar todos los catálogos, cotizaciones, pedidos y recepciones."
        };
        logCard.Controls.Add(_txtLog);
        _txtLog.BringToFront();

        mid.Controls.Add(cntCard, 0, 0);
        mid.Controls.Add(logCard, 1, 0);

        // 3. Historial de importaciones
        Panel histCard = AppTheme.CreateCard("HISTORIAL DE IMPORTACIONES Y MIGRACIONES (import_history)");
        histCard.Dock = DockStyle.Fill;
        histCard.Padding = new Padding(6);
        _gridHistorial = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_gridHistorial, readOnly: true);
        _gridHistorial.Columns.Add(new DataGridViewTextBoxColumn { Name = "Fecha", HeaderText = "Fecha UTC", Width = 140 });
        _gridHistorial.Columns.Add(new DataGridViewTextBoxColumn { Name = "Usuario", HeaderText = "Usuario", Width = 100 });
        _gridHistorial.Columns.Add(new DataGridViewTextBoxColumn { Name = "Tipo", HeaderText = "Origen", Width = 110 });
        _gridHistorial.Columns.Add(new DataGridViewTextBoxColumn { Name = "Leidos", HeaderText = "Leídos", Width = 75 });
        _gridHistorial.Columns.Add(new DataGridViewTextBoxColumn { Name = "Importados", HeaderText = "Importados", Width = 85 });
        _gridHistorial.Columns.Add(new DataGridViewTextBoxColumn { Name = "Omitidos", HeaderText = "Omitidos", Width = 75 });
        _gridHistorial.Columns.Add(new DataGridViewTextBoxColumn { Name = "Estado", HeaderText = "Estado", Width = 100 });
        _gridHistorial.Columns.Add(new DataGridViewTextBoxColumn { Name = "Obs", HeaderText = "Detalle / Observación", Width = 360 });
        histCard.Controls.Add(_gridHistorial);
        _gridHistorial.BringToFront();

        root.Controls.Add(topCard, 0, 0);
        root.Controls.Add(mid, 0, 1);
        root.Controls.Add(histCard, 0, 2);
        Controls.Add(root);

        ContextMenuHelper.AttachGridMenu(
            _gridConteos,
            this,
            () => "Auditoría de Tablas Microsoft Access (BDPañol.mdb)",
            () => _txtMdbPath.Text.Trim(),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Explorar Archivo MDB...", IconKind.Folder, () => RunSafe(BrowseMdbAsync, _btnExplorar), () => _session.HasPermission(PermisoSistema.MigrarBaseDatos)),
                new ContextMenuEntry("Auditar BDPañol.mdb (Solo Lectura)", IconKind.Audit, () => RunSafe(AuditMdbAsync, _btnAuditar), () => _session.HasPermission(PermisoSistema.MigrarBaseDatos)),
                new ContextMenuEntry("Migrar hacia SQLite WAL", IconKind.Import, () => RunSafe(MigrateMdbAsync, _btnMigrar), () => _session.HasPermission(PermisoSistema.MigrarBaseDatos))
            ]);

        ContextMenuHelper.AttachGridMenu(
            _gridHistorial,
            this,
            () => "Historial de Importaciones y Migraciones",
            () => "Registro de import_history SQLite WAL",
            onRefresh: () => RunSafe(LoadHistoryAsync, _btnRefrescar),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Auditar BDPañol.mdb", IconKind.Audit, () => RunSafe(AuditMdbAsync, _btnAuditar), () => _session.HasPermission(PermisoSistema.MigrarBaseDatos)),
                new ContextMenuEntry("Migrar hacia SQLite WAL", IconKind.Import, () => RunSafe(MigrateMdbAsync, _btnMigrar), () => _session.HasPermission(PermisoSistema.MigrarBaseDatos))
            ]);

        ContextMenuHelper.AttachContainerMenu(
            logCard,
            this,
            "Informe de Auditoría y Migración Access",
            () => _txtMdbPath.Text.Trim(),
            () =>
            [
                ("Ruta Origen Access", _txtMdbPath.Text.Trim()),
                ("Resultado Auditoría / Migración", _txtLog.Text)
            ],
            null,
            new ContextMenuEntry("Auditar BD Access", IconKind.Audit, () => RunSafe(AuditMdbAsync, _btnAuditar), () => _session.HasPermission(PermisoSistema.MigrarBaseDatos)),
            new ContextMenuEntry("Migrar hacia SQLite WAL", IconKind.Import, () => RunSafe(MigrateMdbAsync, _btnMigrar), () => _session.HasPermission(PermisoSistema.MigrarBaseDatos)));
    }

    public override async Task ActivateAsync()
    {
        RefreshPermissions();
        await LoadHistoryAsync();
    }

    public override void RefreshPermissions()
    {
        bool canMigrate = _session.HasPermission(PermisoSistema.MigrarBaseDatos);
        EnsureAdminOrWarn(_session, PermisoSistema.MigrarBaseDatos, _btnExplorar, _btnAuditar, _btnMigrar);
        _txtMdbPath.ReadOnly = !canMigrate;
    }

    private async Task BrowseMdbAsync()
    {
        string? curDir = Path.GetDirectoryName(_txtMdbPath.Text.Trim());
        string? safeDir = await ResolveSafeInitialDirectoryAsync(curDir);
        using OpenFileDialog ofd = new()
        {
            Filter = "Base Microsoft Access (*.mdb;*.accdb)|*.mdb;*.accdb|Todos los archivos (*.*)|*.*",
            FileName = Path.GetFileName(_txtMdbPath.Text.Trim())
        };
        if (!string.IsNullOrWhiteSpace(safeDir))
        {
            ofd.InitialDirectory = safeDir;
        }

        if (ofd.ShowDialog(this) == DialogResult.OK)
        {
            _txtMdbPath.Text = ofd.FileName;
            _settings.UltimoMdbPath = ofd.FileName;
            await Task.Run(() => _settingsStore.Save(_settings));
        }
    }

    private async Task AuditMdbAsync()
    {
        string path = _txtMdbPath.Text.Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Debe indicar la ruta al archivo BDPañol.mdb.");
        }

        _settings.UltimoMdbPath = path;
        await Task.Run(() => _settingsStore.Save(_settings));

        SetStatus("Analizando estructura y anomalías en BDPañol.mdb...");
        MdbAuditReport rep = await Task.Run(() => _app.AuditMdbAsync(path));
        _gridConteos.Rows.Clear();
        foreach (KeyValuePair<string, int> kv in rep.ConteoTablas)
        {
            _gridConteos.Rows.Add(kv.Key, kv.Value.ToString("N0", CultureInfo.InvariantCulture));
        }

        StringBuilder sb = new();
        sb.AppendLine(CultureInfo.InvariantCulture, $"Archivo analizado : {rep.RutaArchivo}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Motor OLE DB      : {rep.ProveedorOleDb}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Total tablas      : {rep.ConteoTablas.Count}");
        sb.AppendLine();
        sb.AppendLine("Anomalías históricas detectadas (se corrigen automáticamente al migrar):");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  - DETALLE_PEDIDO huérfanos          : {rep.DetallePedidosHuerfanos}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  - ITEM sin Código SAP               : {rep.ItemsSinCodSap}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  - COSTOS_ITEM literal 'cod sap'     : {rep.CostosConCodSapLiteralInvalido}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  - PEDIDOS swap tasas CLP 2013-2019  : {rep.PedidosConSwapLegacyPesos}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  - PEDIDOS N° SAP '0:00:00'          : {rep.PedidosConSapHoraCero}");
        if (rep.Hallazgos.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Hallazgos:");
            foreach (string h in rep.Hallazgos)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"  * {h}");
            }
        }

        _txtLog.Text = sb.ToString();
        SetStatus("Auditoría de BDPañol.mdb completada.");
    }

    private async Task MigrateMdbAsync()
    {
        string path = _txtMdbPath.Text.Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Debe indicar la ruta al archivo BDPañol.mdb.");
        }

        if (MessageBox.Show(
                this,
                $"Se migrarán todos los registros desde:\n{path}\n\nhacia la base SQLite WAL v3 actual (reemplazando o actualizando registros por clave). ¿Desea continuar?",
                "Confirmar Migración Access -> SQLite WAL v3",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        _settings.UltimoMdbPath = path;
        await Task.Run(() => _settingsStore.Save(_settings));

        SetStatus("Ejecutando migración Access -> SQLite WAL v3 en segundo plano...");
        MdbMigrationSummary sum;
        try
        {
            sum = await Task.Run(() => _app.ImportFromMdbAsync(path));
        }
        catch (Exception ex)
        {
            _txtLog.Text = $"MIGRACIÓN FALLIDA\n\n{ex.Message}";
            SetStatus("Falló la migración Access; consulte el registro de errores indicado en el mensaje.");
            try
            {
                await LoadHistoryAsync();
            }
            catch (Exception historyException)
            {
                AppLogger.Error("AccessImport", "RefreshFailureHistory", "No se pudo actualizar el historial tras el fallo de importación.", historyException);
            }

            throw;
        }

        StringBuilder sb = new();
        sb.AppendLine("MIGRACIÓN COMPLETADA CON ÉXITO");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  Filas Access leídas       : {sum.FilasLeidasOrigen:N0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  Filas aplicadas a SQLite  : {sum.FilasImportadas:N0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  Filas omitidas            : {sum.FilasOmitidas:N0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  ITEM importados            : {sum.ItemsImportados:N0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  GRUPOS importados          : {sum.GruposImportados:N0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  DESTINOS importados        : {sum.DestinosImportados:N0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  COSTOS importados          : {sum.CostosImportados:N0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  COTIZACIONES importadas    : {sum.CotizacionesImportadas:N0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  PEDIDOS importados         : {sum.PedidosImportados:N0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  DETALLES PEDIDO importados : {sum.DetallesPedidoImportados:N0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  RECEPCIONES importadas     : {sum.RecepcionesImportadas:N0}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  Anomalías saneadas         : {sum.AnomaliasCorregidas:N0}");
        if (sum.Advertencias.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Advertencias / Detalles:");
            foreach (string adv in sum.Advertencias)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"  - {adv}");
            }
        }

        _txtLog.Text = sb.ToString();
        SetStatus($"Migración Access completada: {sum.ItemsImportados:N0} ítems, {sum.PedidosImportados:N0} pedidos.");
        await LoadHistoryAsync();
        MessageBox.Show(this, $"Migración finalizada.\nÍtems: {sum.ItemsImportados:N0} | Pedidos: {sum.PedidosImportados:N0} | Anomalías saneadas: {sum.AnomaliasCorregidas:N0}", "Migración Completa", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task LoadHistoryAsync()
    {
        IReadOnlyList<ImportHistoryEntry> rows = await _app.GetImportHistoryAsync();
        _gridHistorial.Rows.Clear();
        foreach (ImportHistoryEntry h in rows)
        {
            _gridHistorial.Rows.Add(
                h.TimestampUtc,
                h.Usuario,
                h.TipoOrigen,
                h.LeidosOrigen,
                h.ImportadosNuevos,
                h.Omitidos,
                h.Estado,
                h.Observacion);
        }
    }
}
