# Release v1.4.4 — Solicitud de Importaciones

**Versión:** `v1.4.4`<br>
**Fecha de Lanzamiento:** `14-12-2026`<br>
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones<br>
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

---

## Paquetes de Distribución

Los artefactos se generan automáticamente por GitHub Actions al publicar el tag `v1.4.4`:

| Artefacto | Tipo | Tamaño | SHA-256 |
| :--- | :--- | ---: | :--- |
| **`SolicitudImportaciones_Setup_v1.4.4_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) | 48,61 MB | `942c6aba75e643cf9b4123ca6fd6e5fbfc75cc7b5817d48f47ad27031533c50e` |
| **`SolicitudImportaciones_Portable_v1.4.4_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) | 67,85 MB | `ea54958d0ba81011a65bc6f1a74e327b9ac19cd9763af1b2ca19a9c7039100c2` |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 | — | — |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.4.4_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.4.4_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador: el asistente preguntará siempre la carpeta de destino (por defecto **`C:\Temp\SolicitudImportaciones\`**), sin requerir permisos de administrador elevados.
4. **Alta inicial:** en una base nueva, cree el primer administrador con usuario y contraseña propios. No existe credencial predeterminada. En bases existentes, la primera entrada después de actualizar solicita cambiar la clave de la cuenta heredada `barriagada`.

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.4.4_win-x64.zip`** en una carpeta local o unidad de red/USB con permiso de escritura.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL) y `Logs\` dentro de la carpeta portable.

---

## Novedades Destacadas de `v1.4.4`

- **Administración CRUD Completa de Usuarios (`SeguridadAuditoriaTab`):** creación, edición de nombre de usuario/nombre completo/perfil RBAC, cambio o generación segura de contraseña PBKDF2-SHA256 con botón **Ver / Generar**, activación, cambio forzado, **Desbloquear** bloqueo temporal, filtro por estado/texto, **Eliminar** protegido (bloquea auto-eliminación y retiro del último Administrador activo) y menú contextual CRUD.
- **Nuevo Módulo 9 — Análisis e Informe de Proformas (`ProformasTab`, `Ctrl+9`):** seguimiento de proformas vinculadas a solicitudes PE/TE por fecha, planta, estado y adjunto, con grillas maestra-detalle, KPIs a 3 decimales, salto a la solicitud PE/TE, apertura de archivo adjunto, vista previa/impresión GDI+ y exportación corporativa a **Excel** y **PDF**.
- **Separación entre `Prev. Solicitud` y `Prev. Ficha` (`v1.4.3`)** y previsualización sin guardar en Solicitudes PE/TE (`v1.4.2`).
- **Lector Dual Access x64/x32 Zero-Dependencias optimizado (`v1.4.1`)**, **CRUD completo con reordenamiento y `DE / PARA / CC` (`v1.4.0`)** y precisión de **3 decimales (`0,000` / `$ #,##0.000`)** en todos los cálculos, exportes e impresión directa.
- **57/57 pruebas automatizadas** aprobadas en `Debug` y `Release`; `0` advertencias y `0` errores con `WarningLevel=9999` y `TreatWarningsAsErrors=true`.

Consulte el [CHANGELOG completo](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/blob/main/CHANGELOG.md) y la [auditoría](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/blob/main/AUDITORIA.md).
