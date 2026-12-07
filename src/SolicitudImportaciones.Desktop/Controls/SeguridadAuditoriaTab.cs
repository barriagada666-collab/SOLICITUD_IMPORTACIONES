using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Módulo 7: Gestión de usuarios, perfiles RBAC (13 permisos) y bitácora inmutable de auditoría.</summary>
public sealed class SeguridadAuditoriaTab : TabControlBase
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly AppSettings _settings;
    private readonly IAppSettingsStore? _settingsStore;

    private readonly TabControl _tabs;
    private bool _suppressSelection;

    // Tab 1: Usuarios
    private readonly DoubleBufferedDataGridView _gridUsuarios;
    private readonly TextBox _txtUsername;
    private readonly TextBox _txtFullName;
    private readonly ComboBox _cbPerfil;
    private readonly TextBox _txtPassword;
    private readonly CheckBox _chkActivo;
    private readonly CheckBox _chkCambiarClave;
    private readonly Button _btnNuevoUsuario;
    private readonly Button _btnGuardarUsuario;
    private int _selectedUserId;
    private List<PerfilRol> _perfiles = [];

    // Tab 2: Perfiles RBAC
    private readonly DoubleBufferedDataGridView _gridPerfiles;
    private readonly TextBox _txtPerfilNombre;
    private readonly TextBox _txtPerfilDesc;
    private readonly CheckedListBox _chkPermisos;
    private readonly Button _btnNuevoPerfil;
    private readonly Button _btnGuardarPerfil;
    private int _selectedPerfilId;

    // Tab 3: Auditoría
    private readonly CheckBox _chkUsarFechas;
    private readonly DateTimePicker _dtpDesde;
    private readonly DateTimePicker _dtpHasta;
    private readonly TextBox _txtFiltroAudit;
    private readonly DoubleBufferedDataGridView _gridAudit;
    private readonly Button _btnBuscarAudit;
    private readonly Button _btnExportAudit;

    public SeguridadAuditoriaTab(ImportacionesAppService app, AuthSessionService session, AppSettings settings, IAppSettingsStore? settingsStore = null)
    {
        _app = app;
        _session = session;
        _settings = settings;
        _settingsStore = settingsStore;

        _tabs = new TabControl { Dock = DockStyle.Fill, Font = AppTheme.FontBodyBold };

        // --- TAB 1: USUARIOS ---
        TabPage tpUsers = new("Usuarios del Sistema") { BackColor = AppTheme.CanvasLight, Padding = new Padding(8) };
        TableLayoutPanel uLayout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        uLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        uLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));

        Panel uCard = AppTheme.CreateCard("USUARIOS REGISTRADOS"); uCard.Dock = DockStyle.Fill; uCard.Padding = new Padding(6);
        _gridUsuarios = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_gridUsuarios, readOnly: true);
        _gridUsuarios.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", Width = 50 });
        _gridUsuarios.Columns.Add(new DataGridViewTextBoxColumn { Name = "User", HeaderText = "Usuario", Width = 115 });
        _gridUsuarios.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nombre", HeaderText = "Nombre Completo", Width = 185 });
        _gridUsuarios.Columns.Add(new DataGridViewTextBoxColumn { Name = "Perfil", HeaderText = "Perfil RBAC", Width = 145 });
        _gridUsuarios.Columns.Add(new DataGridViewTextBoxColumn { Name = "Activo", HeaderText = "Estado", Width = 80 });
        _gridUsuarios.Columns.Add(new DataGridViewTextBoxColumn { Name = "Ultimo", HeaderText = "Último Acceso", Width = 135 });
        _gridUsuarios.SelectionChanged += (_, _) => OnUsuarioSelected();
        uCard.Controls.Add(_gridUsuarios);
        _gridUsuarios.BringToFront();

        Panel uForm = AppTheme.CreateCard("CREDENCIALES Y ROL DE USUARIO"); uForm.Dock = DockStyle.Fill;
        FlowLayoutPanel uf = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(4, 10, 4, 4) };
        uf.Controls.Add(new Label { Text = "Nombre de Usuario :", Font = AppTheme.FontBodyBold, AutoSize = true });
        _txtUsername = AppTheme.CreateTextBox(300, "ej. jperez"); uf.Controls.Add(_txtUsername);

        uf.Controls.Add(new Label { Text = "Nombre Completo :", Font = AppTheme.FontBodyBold, AutoSize = true, Margin = new Padding(0, 8, 0, 0) });
        _txtFullName = AppTheme.CreateTextBox(300, "Nombre y Apellido"); uf.Controls.Add(_txtFullName);

        uf.Controls.Add(new Label { Text = "Perfil / Rol RBAC :", Font = AppTheme.FontBodyBold, AutoSize = true, Margin = new Padding(0, 8, 0, 0) });
        _cbPerfil = AppTheme.CreateComboBox(300); uf.Controls.Add(_cbPerfil);

        uf.Controls.Add(new Label { Text = "Contraseña (vacía para conservar) :", Font = AppTheme.FontBodyBold, AutoSize = true, Margin = new Padding(0, 8, 0, 0) });
        _txtPassword = AppTheme.CreateTextBox(300, "Mín. 8 caracteres, letras y números");
        _txtPassword.UseSystemPasswordChar = true;
        uf.Controls.Add(_txtPassword);

        _chkActivo = new CheckBox { Text = "Cuenta Activa", Checked = true, Font = AppTheme.FontBodyBold, AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
        _chkCambiarClave = new CheckBox { Text = "Exigir cambio de clave en próximo inicio", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(0, 4, 0, 10) };
        uf.Controls.AddRange([_chkActivo, _chkCambiarClave]);

        FlowLayoutPanel uBtns = new() { AutoSize = true, WrapContents = true };
        _btnNuevoUsuario = AppTheme.CreateButton("Nuevo Usuario", IconKind.Plus, ButtonVariant.Secondary, (_, _) => ClearUserForm(), "Prepara el formulario para crear un usuario nuevo", ToolTipControl);
        _btnGuardarUsuario = AppTheme.CreateButton("Guardar Usuario", IconKind.Save, ButtonVariant.Success, (_, _) => RunSafe(SaveUsuarioAsync, _btnGuardarUsuario), "Crea o actualiza usuario y contraseña PBKDF2", ToolTipControl);
        uBtns.Controls.AddRange([_btnNuevoUsuario, _btnGuardarUsuario]);
        uf.Controls.Add(uBtns);
        uForm.Controls.Add(uf);
        uf.BringToFront();

        uLayout.Controls.Add(uCard, 0, 0);
        uLayout.Controls.Add(uForm, 1, 0);
        tpUsers.Controls.Add(uLayout);

        // --- TAB 2: PERFILES RBAC ---
        TabPage tpPerfiles = new("Perfiles y Permisos RBAC") { BackColor = AppTheme.CanvasLight, Padding = new Padding(8) };
        TableLayoutPanel pLayout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        pLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        pLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));

        Panel pCard = AppTheme.CreateCard("PERFILES DE SEGURIDAD"); pCard.Dock = DockStyle.Fill; pCard.Padding = new Padding(6);
        _gridPerfiles = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_gridPerfiles, readOnly: true);
        _gridPerfiles.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", Width = 45 });
        _gridPerfiles.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nombre", HeaderText = "Perfil", Width = 165 });
        _gridPerfiles.Columns.Add(new DataGridViewTextBoxColumn { Name = "Desc", HeaderText = "Descripción", Width = 200 });
        _gridPerfiles.Columns.Add(new DataGridViewTextBoxColumn { Name = "Permisos", HeaderText = "Permisos", Width = 75 });
        _gridPerfiles.SelectionChanged += (_, _) => OnPerfilSelected();
        pCard.Controls.Add(_gridPerfiles);
        _gridPerfiles.BringToFront();

        Panel pForm = AppTheme.CreateCard("PERMISOS ASIGNADOS AL PERFIL"); pForm.Dock = DockStyle.Fill;
        TableLayoutPanel pf = new() { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1, Padding = new Padding(4, 8, 4, 4) };
        pf.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pf.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pf.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        pf.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        FlowLayoutPanel pfTop = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        pfTop.Controls.Add(new Label { Text = "Nombre Perfil :", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(0, 7, 4, 0) });
        _txtPerfilNombre = AppTheme.CreateTextBox(180); pfTop.Controls.Add(_txtPerfilNombre);
        pfTop.Controls.Add(new Label { Text = "Descripción :", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(8, 7, 4, 0) });
        _txtPerfilDesc = AppTheme.CreateTextBox(220); pfTop.Controls.Add(_txtPerfilDesc);

        _chkPermisos = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            Font = AppTheme.FontBody,
            BorderStyle = BorderStyle.FixedSingle
        };
        foreach (PermisoSistema p in Enum.GetValues<PermisoSistema>())
        {
            _chkPermisos.Items.Add(p);
        }

        FlowLayoutPanel pBtns = new() { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        _btnNuevoPerfil = AppTheme.CreateButton("Nuevo Perfil", IconKind.Plus, ButtonVariant.Secondary, (_, _) => ClearPerfilForm(), "Crea un nuevo perfil personalizado", ToolTipControl);
        _btnGuardarPerfil = AppTheme.CreateButton("Guardar Perfil y Permisos", IconKind.Save, ButtonVariant.Success, (_, _) => RunSafe(SavePerfilAsync, _btnGuardarPerfil), "Aplica inmediatamente la matriz RBAC del perfil", ToolTipControl);
        pBtns.Controls.AddRange([_btnNuevoPerfil, _btnGuardarPerfil]);

        pf.Controls.Add(pfTop, 0, 0);
        pf.Controls.Add(new Label { Text = "Permisos Habilitados :", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(0, 6, 0, 2) }, 0, 1);
        pf.Controls.Add(_chkPermisos, 0, 2);
        pf.Controls.Add(pBtns, 0, 3);
        pForm.Controls.Add(pf);
        pf.BringToFront();

        pLayout.Controls.Add(pCard, 0, 0);
        pLayout.Controls.Add(pForm, 1, 0);
        tpPerfiles.Controls.Add(pLayout);

        // --- TAB 3: BITÁCORA DE AUDITORÍA ---
        TabPage tpAudit = new("Bitácora de Auditoría") { BackColor = AppTheme.CanvasLight, Padding = new Padding(8) };
        TableLayoutPanel aLayout = new() { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        aLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        aLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        FlowLayoutPanel aFilter = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 6) };
        _chkUsarFechas = new CheckBox { Text = "Filtrar rango :", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(0, 7, 4, 0) };
        _dtpDesde = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Font = AppTheme.FontBody, Value = DateTime.Today.AddDays(-7), Enabled = false };
        _dtpHasta = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Font = AppTheme.FontBody, Value = DateTime.Today, Enabled = false };
        _chkUsarFechas.CheckedChanged += (_, _) =>
        {
            _dtpDesde.Enabled = _chkUsarFechas.Checked;
            _dtpHasta.Enabled = _chkUsarFechas.Checked;
            RunSafe(LoadAuditAsync);
        };
        _dtpDesde.ValueChanged += (_, _) => { if (_chkUsarFechas.Checked) RunSafe(LoadAuditAsync); };
        _dtpHasta.ValueChanged += (_, _) => { if (_chkUsarFechas.Checked) RunSafe(LoadAuditAsync); };
        _txtFiltroAudit = AppTheme.CreateTextBox(210, "Usuario, acción, entidad o ID...");
        _txtFiltroAudit.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                RunSafe(LoadAuditAsync, _btnBuscarAudit);
            }
        };
        _btnBuscarAudit = AppTheme.CreateButton("Consultar Bitácora", IconKind.Search, ButtonVariant.Primary, (_, _) => RunSafe(LoadAuditAsync, _btnBuscarAudit), "Consulta eventos de seguridad y operaciones registradas", ToolTipControl);
        _btnExportAudit = AppTheme.CreateButton("Exportar Auditoría Excel", IconKind.Excel, ButtonVariant.Secondary, (_, _) => RunSafe(ExportAuditExcelAsync, _btnExportAudit), "Exporta la bitácora filtrada a Excel (.xlsx)", ToolTipControl);
        aFilter.Controls.AddRange([_chkUsarFechas, _dtpDesde, _dtpHasta, _txtFiltroAudit, _btnBuscarAudit, _btnExportAudit]);

        Panel aCard = AppTheme.CreateCard(); aCard.Dock = DockStyle.Fill; aCard.Padding = new Padding(1);
        _gridAudit = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_gridAudit, readOnly: true);
        _gridAudit.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", Width = 60 });
        _gridAudit.Columns.Add(new DataGridViewTextBoxColumn { Name = "Fecha", HeaderText = "Timestamp UTC", Width = 150 });
        _gridAudit.Columns.Add(new DataGridViewTextBoxColumn { Name = "Usuario", HeaderText = "Usuario", Width = 110 });
        _gridAudit.Columns.Add(new DataGridViewTextBoxColumn { Name = "Accion", HeaderText = "Acción", Width = 140 });
        _gridAudit.Columns.Add(new DataGridViewTextBoxColumn { Name = "Entidad", HeaderText = "Entidad", Width = 105 });
        _gridAudit.Columns.Add(new DataGridViewTextBoxColumn { Name = "Reg", HeaderText = "Registro ID", Width = 110 });
        _gridAudit.Columns.Add(new DataGridViewTextBoxColumn { Name = "Detalle", HeaderText = "Detalle de Auditoría", Width = 360 });
        aCard.Controls.Add(_gridAudit);

        aLayout.Controls.Add(aFilter, 0, 0);
        aLayout.Controls.Add(aCard, 0, 1);
        tpAudit.Controls.Add(aLayout);

        _tabs.TabPages.AddRange([tpUsers, tpPerfiles, tpAudit]);
        Controls.Add(_tabs);

        ContextMenuHelper.AttachGridMenu(
            _gridUsuarios,
            this,
            () => "Usuarios del Sistema (RBAC)",
            () => $"Total: {_gridUsuarios.Rows.Count} cuentas",
            onRefresh: () => RunSafe(() => LoadUsuariosAsync()),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Nuevo Usuario", IconKind.Plus, ClearUserForm, () => _session.HasPermission(PermisoSistema.AdministrarSeguridad)),
                new ContextMenuEntry("Guardar Usuario Actual", IconKind.Save, () => RunSafe(SaveUsuarioAsync, _btnGuardarUsuario), () => _session.HasPermission(PermisoSistema.AdministrarSeguridad))
            ]);

        ContextMenuHelper.AttachGridMenu(
            _gridPerfiles,
            this,
            () => "Perfiles y Permisos RBAC",
            () => $"Total: {_gridPerfiles.Rows.Count} perfiles",
            onRefresh: () => RunSafe(() => LoadPerfilesAsync()),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Nuevo Perfil RBAC", IconKind.Plus, ClearPerfilForm, () => _session.HasPermission(PermisoSistema.AdministrarSeguridad)),
                new ContextMenuEntry("Guardar Perfil y Permisos", IconKind.Save, () => RunSafe(SavePerfilAsync), () => _session.HasPermission(PermisoSistema.AdministrarSeguridad))
            ]);

        ContextMenuHelper.AttachGridMenu(
            _gridAudit,
            this,
            () => "Bitácora de Auditoría e Inicios de Sesión",
            () => $"Filtro: '{_txtFiltroAudit.Text.Trim()}' · {_gridAudit.Rows.Count} eventos",
            onRefresh: () => RunSafe(LoadAuditAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Exportar Bitácora a Excel (.xlsx)", IconKind.Excel, () => RunSafe(ExportAuditExcelAsync), () => _session.HasPermission(PermisoSistema.AdministrarSeguridad))
            ]);
    }

    public override async Task ActivateAsync()
    {
        RefreshPermissions();
        if (!_session.HasPermission(PermisoSistema.AdministrarSeguridad))
        {
            SetStatus("Acceso restringido: requiere permiso AdministrarSeguridad.");
            return;
        }

        await LoadPerfilesAsync();
        await LoadUsuariosAsync();
        await LoadAuditAsync();
    }

    public override void RefreshPermissions()
    {
        bool canSec = _session.HasPermission(PermisoSistema.AdministrarSeguridad);
        EnsureAdminOrWarn(_session, PermisoSistema.AdministrarSeguridad, _btnNuevoUsuario, _btnGuardarUsuario, _btnNuevoPerfil, _btnGuardarPerfil, _btnBuscarAudit, _btnExportAudit);
        _txtUsername.ReadOnly = !canSec || _selectedUserId > 0;
        _txtFullName.ReadOnly = !canSec;
        _cbPerfil.Enabled = canSec;
        _txtPassword.ReadOnly = !canSec;
        _chkActivo.Enabled = canSec;
        _chkCambiarClave.Enabled = canSec;
        _txtPerfilNombre.ReadOnly = !canSec;
        _txtPerfilDesc.ReadOnly = !canSec;
        _chkPermisos.Enabled = canSec;
    }

    private async Task LoadPerfilesAsync(int? selectId = null)
    {
        _perfiles = [.. await _app.GetPerfilesAsync()];
        DataGridViewRow[] rows = new DataGridViewRow[_perfiles.Count];
        _cbPerfil.BeginUpdate();
        try
        {
            _cbPerfil.Items.Clear();
            for (int i = 0; i < _perfiles.Count; i++)
            {
                PerfilRol p = _perfiles[i];
                _cbPerfil.Items.Add(p);
                rows[i] = AppTheme.CreateStyledRow(_gridPerfiles, p, p.Id, p.Nombre, p.Descripcion, p.Permisos.Count);
            }

            _cbPerfil.DisplayMember = nameof(PerfilRol.Nombre);
            if (_cbPerfil.Items.Count > 0 && _cbPerfil.SelectedIndex < 0)
            {
                _cbPerfil.SelectedIndex = 0;
            }
        }
        finally
        {
            _cbPerfil.EndUpdate();
        }

        _suppressSelection = true;
        try
        {
            AppTheme.PopulateGridFast(_gridPerfiles, rows);
            int targetId = selectId ?? _selectedPerfilId;
            if (targetId > 0)
            {
                foreach (DataGridViewRow r in _gridPerfiles.Rows)
                {
                    if (r.Tag is PerfilRol p && p.Id == targetId)
                    {
                        _gridPerfiles.ClearSelection();
                        r.Selected = true;
                        _gridPerfiles.CurrentCell = r.Cells[0];
                        break;
                    }
                }
            }
        }
        finally
        {
            _suppressSelection = false;
        }

        OnPerfilSelected();
    }

    private async Task LoadUsuariosAsync(int? selectId = null)
    {
        IReadOnlyList<Usuario> users = await _app.GetUsuariosAsync();
        DataGridViewRow[] rows = new DataGridViewRow[users.Count];
        for (int i = 0; i < users.Count; i++)
        {
            Usuario u = users[i];
            rows[i] = AppTheme.CreateStyledRow(
                _gridUsuarios,
                u,
                u.Id,
                u.NombreUsuario,
                u.NombreCompleto,
                u.NombrePerfil,
                u.Activo ? "Activo" : "Inactivo",
                string.IsNullOrWhiteSpace(u.UltimoAccesoUtc) ? "—" : u.UltimoAccesoUtc);
        }

        _suppressSelection = true;
        try
        {
            AppTheme.PopulateGridFast(_gridUsuarios, rows);
            int targetId = selectId ?? _selectedUserId;
            if (targetId > 0)
            {
                foreach (DataGridViewRow r in _gridUsuarios.Rows)
                {
                    if (r.Tag is Usuario u && u.Id == targetId)
                    {
                        _gridUsuarios.ClearSelection();
                        r.Selected = true;
                        _gridUsuarios.CurrentCell = r.Cells[0];
                        break;
                    }
                }
            }
        }
        finally
        {
            _suppressSelection = false;
        }

        OnUsuarioSelected();
    }

    private void ClearUserForm()
    {
        _selectedUserId = 0;
        _txtUsername.ReadOnly = !_session.HasPermission(PermisoSistema.AdministrarSeguridad);
        _txtUsername.Clear();
        _txtFullName.Clear();
        _txtPassword.Clear();
        _chkActivo.Checked = true;
        _chkCambiarClave.Checked = true;
        _txtUsername.Focus();
    }

    private void OnUsuarioSelected()
    {
        if (_suppressSelection) return;
        if (_gridUsuarios.SelectedRows.Count == 0 || _gridUsuarios.SelectedRows[0].Tag is not Usuario u)
        {
            return;
        }

        _selectedUserId = u.Id;
        _txtUsername.Text = u.NombreUsuario;
        _txtUsername.ReadOnly = true;
        _txtFullName.Text = u.NombreCompleto;
        _txtPassword.Clear();
        _chkActivo.Checked = u.Activo;
        _chkCambiarClave.Checked = u.DebeCambiarClave;

        for (int i = 0; i < _cbPerfil.Items.Count; i++)
        {
            if (_cbPerfil.Items[i] is PerfilRol p && p.Id == u.PerfilId)
            {
                _cbPerfil.SelectedIndex = i;
                break;
            }
        }
    }

    private async Task SaveUsuarioAsync()
    {
        PerfilRol? perfil = _cbPerfil.SelectedItem as PerfilRol;
        if (perfil is null)
        {
            throw new ArgumentException("Seleccione un perfil RBAC.");
        }

        Usuario req = new()
        {
            Id = _selectedUserId,
            NombreUsuario = _txtUsername.Text.Trim(),
            NombreCompleto = _txtFullName.Text.Trim(),
            PerfilId = perfil.Id,
            Activo = _chkActivo.Checked,
            DebeCambiarClave = _chkCambiarClave.Checked
        };
        string? pwd = string.IsNullOrWhiteSpace(_txtPassword.Text) ? null : _txtPassword.Text;

        Usuario saved = await Task.Run(() => _app.SaveUsuarioAsync(req, pwd));
        _selectedUserId = saved.Id;
        _txtPassword.Clear();
        SetStatus($"Usuario '{saved.NombreUsuario}' guardado correctamente.");
        await LoadUsuariosAsync(saved.Id);
    }

    private void ClearPerfilForm()
    {
        _selectedPerfilId = 0;
        _txtPerfilNombre.Clear();
        _txtPerfilDesc.Clear();
        for (int i = 0; i < _chkPermisos.Items.Count; i++)
        {
            _chkPermisos.SetItemChecked(i, false);
        }
        _txtPerfilNombre.Focus();
    }

    private void OnPerfilSelected()
    {
        if (_suppressSelection) return;
        if (_gridPerfiles.SelectedRows.Count == 0 || _gridPerfiles.SelectedRows[0].Tag is not PerfilRol p)
        {
            return;
        }

        _selectedPerfilId = p.Id;
        _txtPerfilNombre.Text = p.Nombre;
        _txtPerfilDesc.Text = p.Descripcion;

        HashSet<PermisoSistema> set = [.. p.Permisos];
        for (int i = 0; i < _chkPermisos.Items.Count; i++)
        {
            if (_chkPermisos.Items[i] is PermisoSistema perm)
            {
                _chkPermisos.SetItemChecked(i, set.Contains(perm));
            }
        }
    }

    private async Task SavePerfilAsync()
    {
        List<PermisoSistema> permisos = [];
        foreach (object item in _chkPermisos.CheckedItems)
        {
            if (item is PermisoSistema perm)
            {
                permisos.Add(perm);
            }
        }

        PerfilRol saved = await _app.SavePerfilAsync(new PerfilRol
        {
            Id = _selectedPerfilId,
            Nombre = _txtPerfilNombre.Text.Trim(),
            Descripcion = _txtPerfilDesc.Text.Trim(),
            Permisos = permisos
        });

        _selectedPerfilId = saved.Id;
        SetStatus(saved.Id == _session.CurrentUser?.PerfilId
            ? $"Perfil '{saved.Nombre}' actualizado ({saved.Permisos.Count} permisos). Reinicie sesión para aplicar en su sesión actual."
            : $"Perfil '{saved.Nombre}' guardado ({saved.Permisos.Count} permisos).");
        await LoadPerfilesAsync(saved.Id);
    }

    private async Task LoadAuditAsync()
    {
        if (_chkUsarFechas.Checked && _dtpDesde.Value.Date > _dtpHasta.Value.Date)
        {
            MessageBox.Show(this, "La fecha inicial no puede ser posterior a la fecha final.", "Rango de Fechas Inválido", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        DateTime? desde = _chkUsarFechas.Checked ? _dtpDesde.Value.Date.ToUniversalTime() : null;
        DateTime? hasta = _chkUsarFechas.Checked ? _dtpHasta.Value.Date.AddDays(1).AddSeconds(-1).ToUniversalTime() : null;
        string filtro = _txtFiltroAudit.Text;

        IReadOnlyList<AuditEntry> rows = await Task.Run(() => _app.GetAuditLogsAsync(desde, hasta, filtro, 500));
        DataGridViewRow[] gridRows = new DataGridViewRow[rows.Count];
        for (int i = 0; i < rows.Count; i++)
        {
            AuditEntry e = rows[i];
            gridRows[i] = AppTheme.CreateStyledRow(_gridAudit, e, e.Id, e.TimestampUtc, e.Usuario, e.Accion, e.Entidad, e.RegistroId, e.Detalle);
        }

        AppTheme.PopulateGridFast(_gridAudit, gridRows);
        SetStatus($"Auditoría consultada: {rows.Count} eventos mostrados.");
    }

    private async Task ExportAuditExcelAsync()
    {
        if (_chkUsarFechas.Checked && _dtpDesde.Value.Date > _dtpHasta.Value.Date)
        {
            MessageBox.Show(this, "La fecha inicial no puede ser posterior a la fecha final.", "Rango de Fechas Inválido", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        DateTime? desde = _chkUsarFechas.Checked ? _dtpDesde.Value.Date.ToUniversalTime() : null;
        DateTime? hasta = _chkUsarFechas.Checked ? _dtpHasta.Value.Date.AddDays(1).AddSeconds(-1).ToUniversalTime() : null;
        string filtro = _txtFiltroAudit.Text;

        await RunExportDialogAsync(
            "Libro de Excel (*.xlsx)|*.xlsx",
            "xlsx",
            $"Auditoria_Seguridad_{DateTime.Today:yyyyMMdd}",
            _settings,
            _settingsStore,
            filePath => Task.Run(() => _app.ExportAuditoriaAsync(filePath, desde, hasta, filtro)));
    }
}
