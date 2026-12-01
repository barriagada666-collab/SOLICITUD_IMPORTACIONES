using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Domain.Entities;

/// <summary>Perfil o rol configurable de seguridad.</summary>
public sealed class PerfilRol
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public bool EsSistema { get; set; }
    public IReadOnlyList<PermisoSistema> Permisos { get; set; } = [];
}

/// <summary>Usuario autenticable en la plataforma.</summary>
public sealed class Usuario
{
    public int Id { get; set; }
    public string NombreUsuario { get; set; } = string.Empty;
    public string NombreCompleto { get; set; } = string.Empty;
    public int PerfilId { get; set; }
    public string NombrePerfil { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string PasswordSalt { get; set; } = string.Empty;
    public bool Activo { get; set; } = true;
    public bool DebeCambiarClave { get; set; }
    public int IntentosFallidos { get; set; }
    public DateTime? BloqueadoHastaUtc { get; set; }
    public IReadOnlyList<PermisoSistema> Permisos { get; set; } = [];
    public string CreadoEnUtc { get; set; } = string.Empty;
    public string UltimoAccesoUtc { get; set; } = string.Empty;
}

/// <summary>Entrada inmutable de auditoría de operaciones y seguridad.</summary>
public sealed class AuditEntry
{
    public long Id { get; set; }
    public string TimestampUtc { get; set; } = string.Empty;
    public string Usuario { get; set; } = string.Empty;
    public string Accion { get; set; } = string.Empty;
    public string Entidad { get; set; } = string.Empty;
    public string RegistroId { get; set; } = string.Empty;
    public string Detalle { get; set; } = string.Empty;
}

/// <summary>Historial de importaciones desde Access MDB o Excel SAP.</summary>
public sealed class ImportHistoryEntry
{
    public long Id { get; set; }
    public string TimestampUtc { get; set; } = string.Empty;
    public string Usuario { get; set; } = string.Empty;
    public string TipoOrigen { get; set; } = string.Empty;
    public string OrigenDetalle { get; set; } = string.Empty;
    public string DestinoDetalle { get; set; } = string.Empty;
    public int LeidosOrigen { get; set; }
    public int ImportadosNuevos { get; set; }
    public int Omitidos { get; set; }
    public string Estado { get; set; } = "COMPLETADA";
    public string Observacion { get; set; } = string.Empty;
}

/// <summary>Resultado detallado de auditoría previa de BDPañol.mdb.</summary>
public sealed class MdbAuditReport
{
    public string RutaArchivo { get; set; } = string.Empty;
    public string ProveedorOleDb { get; set; } = string.Empty;
    public Dictionary<string, int> ConteoTablas { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public int DetallePedidosHuerfanos { get; set; }
    public int ItemsSinCodSap { get; set; }
    public int CostosConCodSapLiteralInvalido { get; set; }
    public int PedidosConSwapLegacyPesos { get; set; }
    public int PedidosConSapHoraCero { get; set; }
    public List<string> Hallazgos { get; set; } = [];
}

/// <summary>Resumen cuantitativo posterior a una migración completa desde BDPañol.mdb.</summary>
public sealed class MdbMigrationSummary
{
    public int ItemsImportados { get; set; }
    public int GruposImportados { get; set; }
    public int DestinosImportados { get; set; }
    public int CostosImportados { get; set; }
    public int ConsultasImportadas { get; set; }
    public int ItemsConsultaImportados { get; set; }
    public int CotizacionesImportadas { get; set; }
    public int PedidosImportados { get; set; }
    public int DetallesPedidoImportados { get; set; }
    public int RecepcionesImportadas { get; set; }
    public int AnomaliasCorregidas { get; set; }
    public List<string> Advertencias { get; set; } = [];
}

/// <summary>Resultado del análisis previo de un archivo de consulta SAP P020.</summary>
public sealed class SapImportPreview
{
    public string RutaArchivo { get; set; } = string.Empty;
    public DateOnly FechaConsulta { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public TimeOnly HoraConsulta { get; set; } = TimeOnly.FromDateTime(DateTime.Now);
    public string UsuarioSap { get; set; } = string.Empty;
    public List<ItemConsultaStock> Filas { get; set; } = [];
    public List<string> Advertencias { get; set; } = [];
}
