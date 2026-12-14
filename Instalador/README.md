# Release v1.4.0 — Solicitud de Importaciones

**Versión:** `v1.4.0`<br>
**Fecha de Lanzamiento:** `14-12-2026`<br>
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones<br>
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

---

## Paquetes de Distribución

Los artefactos se generan automáticamente por GitHub Actions al publicar el tag `v1.4.0`:

| Artefacto | Tipo | Tamaño | SHA-256 |
| :--- | :--- | ---: | :--- |
| **`SolicitudImportaciones_Setup_v1.4.0_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) | 48,59 MB | `b06e30a7e699bba4a88362252324d9d083e2676c3930c4e59ac406299d152270` |
| **`SolicitudImportaciones_Portable_v1.4.0_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) | 67,82 MB | `a48b83bba92e2c63736cc89fc8be193e7b1628c9c735d505c5b16b1bdac440e8` |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 | — | — |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.4.0_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.4.0_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador: el asistente preguntará siempre la carpeta de destino (por defecto **`C:\Temp\SolicitudImportaciones\`**), sin requerir permisos de administrador elevados.
4. **Alta inicial:** en una base nueva, cree el primer administrador con usuario y contraseña propios. No existe credencial predeterminada. En bases existentes, la primera entrada después de actualizar solicita cambiar la clave de la cuenta heredada `barriagada`.

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.4.0_win-x64.zip`** en una carpeta local o unidad USB/red con permiso de escritura.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL) y `Logs\` dentro de la carpeta portable.

---

## Novedades Destacadas de `v1.4.0`

- **CRUD completo y reordenamiento de líneas PE/TE:** edición directa en grilla o mediante `DetallePedidoDialog` para N°, Cód. SAP, Cód. Proveedor, Destino, Proforma, Denominación, Cantidad, Valor y Moneda; botones y menú contextual para **Subir**, **Bajar** y **Duplicar Línea**, con sincronización automática hacia el catálogo maestro `ITEM`.
- **Bloque `DE / PARA / CC` editable por solicitud:** diálogo `RemitentesDestinatariosDialog` con valores predeterminados por planta y persistencia por pedido (esquema SQLite v6).
- **Precisión de 3 decimales (`0,000` / `$ #,##0.000`)** en todos los cálculos, grillas, KPIs, Excel, PDF e Impresión Directa GDI+ (sin bloques heredados de consulta).
- **55/55 pruebas automatizadas** aprobadas en `Debug` y `Release`; `0` advertencias y `0` errores con `WarningLevel=9999` y `TreatWarningsAsErrors=true`.

Consulte el [CHANGELOG completo](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/blob/main/CHANGELOG.md) y la [auditoría](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/blob/main/AUDITORIA.md).
