# Release v1.4.5 — Solicitud de Importaciones

**Versión:** `v1.4.5`<br>
**Fecha de Lanzamiento:** `14-12-2026`<br>
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones<br>
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

---

## Paquetes de Distribución

Los artefactos se generan automáticamente por GitHub Actions al publicar el tag `v1.4.5`:

| Artefacto | Tipo | Tamaño | SHA-256 |
| :--- | :--- | ---: | :--- |
| **`SolicitudImportaciones_Setup_v1.4.5_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) | 48,61 MB | `f9f599731b09e739f3879ab446b7dbfdcf304293747f8d9f36216e5b9e9e86e8` |
| **`SolicitudImportaciones_Portable_v1.4.5_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) | 67,85 MB | `ad6cebeb9daeb060705b92467f3186b37dc6247ae5fadcb5a878bf329d2da8d7` |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 | — | — |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.4.5_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.4.5_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador: el asistente preguntará siempre la carpeta de destino (por defecto **`C:\Temp\SolicitudImportaciones\`**), sin requerir permisos de administrador elevados.
4. **Alta inicial:** en una base nueva, cree el primer administrador con usuario y contraseña propios. No existe credencial predeterminada. En bases existentes, la primera entrada después de actualizar solicita cambiar la clave de la cuenta heredada `barriagada`.

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.4.5_win-x64.zip`** en una carpeta local o unidad de red/USB con permiso de escritura.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL) y `Logs\` dentro de la carpeta portable.

---

## Novedades Destacadas de `v1.4.5`

- **Soporte Real de Descuentos Históricos y Reparación en Análisis de Proformas (`ImportacionCalculator`, `DetallePedidoDialog`, `PedidosTab`):** admite líneas de descuento legítimas migradas desde `BDPañol.mdb` (`PE-336`, `PE-601`, `PE-953` con cantidad o costo negativo excluyente) rechazando únicamente valores doble-negativos inválidos, y sanea marcadores heredados `'0'` sin archivo adjunto.
- **Optimización SQLite WAL v3 (Esquema `v8`) y `ProformasTab`:** índices dedicados (`idx_det_pedido_proforma_nc`, `idx_pedido_proforma_id_nc`), cancelación de consultas en vuelo, limpieza en 1 consulta (`_suppressFilterEvents`) y comprobación asíncrona de archivos UNC sin bloquear la interfaz.
- **Administración CRUD Completa de Usuarios (`v1.4.4`) y Análisis de Proformas (`Ctrl+9`):** gestión completa de usuarios RBAC (`Desbloquear`, `Eliminar`, editar `NombreUsuario`, **Ver / Generar** clave) y análisis maestro-detalle de proformas a 3 decimales.
- **Separación entre `Prev. Solicitud` y `Prev. Ficha` (`v1.4.3`)** y lector dual Access x64/x32 (`v1.4.1`).
- **58/58 pruebas automatizadas** aprobadas en `Debug` y `Release`; `0` advertencias y `0` errores con `WarningLevel=9999` y `TreatWarningsAsErrors=true`.

Consulte el [CHANGELOG completo](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/blob/main/CHANGELOG.md) y la [auditoría](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/blob/main/AUDITORIA.md).
