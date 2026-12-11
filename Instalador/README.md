# Entrega Oficial Release v1.3.1 — Solicitud de Importaciones

**Versión:** `v1.3.1`  
**Fecha de Lanzamiento:** `11-12-2026`  
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones  
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

> Los nombres y checksums de esta guía identifican los artefactos publicados `v1.3.1`. Los cambios de auditoría descritos en el README del repositorio aún no están incluidos en esos artefactos; no los trate como una nueva versión instalada.

---

## Paquetes de Distribución (`Instalador/`)

| Artefacto | Tipo | Tamaño | SHA-256 |
| :--- | :--- | :---: | :--- |
| **`SolicitudImportaciones_Setup_v1.3.1_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) | 48,52 MB | `d29adcb0e73c0c8c2b9bb3017490b027d0896c08d88145dd515286b64b5ba80a` |
| **`SolicitudImportaciones_Portable_v1.3.1_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) | 67,73 MB | `2362681b17660d2bf1ba7114f7469a3622753d26d94df243a7b37552466a84e1` |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 | < 1 KB | Ver archivo adjunto en Release |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.3.1_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.3.1).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.3.1_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador: el asistente preguntará siempre la carpeta de destino (proponiendo **`C:\Temp\SolicitudImportaciones\`** por defecto, incluso en actualizaciones o reinstalaciones, sin requerir permisos de administrador elevados).
4. En una base nueva, cree el primer administrador en el asistente de inicio usando una contraseña elegida por la organización. En bases existentes, la primera entrada después de actualizar solicita cambiar la clave de la cuenta heredada `barriagada`. Revise [la auditoría de seguridad](../docs/AUDITORIA_REVISION.md) y rote cualquier clave inicial previamente distribuida.

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.3.1_win-x64.zip`** en una carpeta local o unidad USB/red.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL v3) y `Logs\` aislados dentro de la misma carpeta portable.

---

## Novedades Destacadas de `v1.3.1`

- **Instalador Inno Setup 7 con Selección Obligatoria de Ruta (`C:\Temp\SolicitudImportaciones\`):** Configurado con `DefaultDirName=C:\Temp\SolicitudImportaciones`, `DisableDirPage=no`, `UsePreviousAppDir=no` y `AlwaysShowDirOnReadyPage=yes` para mostrar siempre la selección de destino sin reutilizar silenciosamente carpetas de versiones anteriores.
- **Limpieza Completa de Consulta SAP & Filtro Mensual en Informes (`v1.3.0`–`v1.3.1`):** **8 módulos (`Ctrl+1`..`Ctrl+8`)**, **12 permisos RBAC**, esquema **v5** sobre **SQLite WAL v3**, filtro de fechas activado del `1° día del mes en curso` a `hoy` por defecto y al pulsar **Limpiar**, sin columnas recortadas.
- **41/41 pruebas automatizadas aprobadas** en `Debug` (`25 s`) y `Release` (`25 s`) (`0 errores, 0 advertencias`, compilación estricta `WarningLevel=9999` + `TreatWarningsAsErrors=true`).
