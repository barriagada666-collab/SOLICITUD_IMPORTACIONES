# Entrega Oficial Release v1.2.2 — Solicitud de Importaciones

**Versión:** `v1.2.2`  
**Fecha de Lanzamiento:** `07-12-2026`  
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones  
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

---

## Paquetes de Distribución (`Instalador/`)

| Artefacto | Tipo | Tamaño | SHA-256 |
| :--- | :--- | :---: | :--- |
| **`SolicitudImportaciones_Setup_v1.2.2_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) | 48,51 MB | `cdc44c48e469064f8766cea6bb95ff47f389db9fca6e4465e5141a5523ba600a` |
| **`SolicitudImportaciones_Portable_v1.2.2_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) | 67,73 MB | `ea42c6500c3fdff336c76b6c521f4b7a3bf498ca3c3b6c1dd892182992c61339` |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 | < 1 KB | Ver archivo adjunto en Release |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.2.2_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.2.2).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.2.2_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador (instala por defecto en `%LocalAppData%\Cambiaso\SolicitudImportaciones` sin requerir privilegios de administrador elevados).
4. Inicie la aplicación e ingrese con la cuenta administrativa configurada **`barriagada`** / **`Cambias0`** (modifíquela desde el botón **Clave** o **Seguridad y Auditoría `Ctrl+9`**).
5. Opcionalmente configure su clave de **SAP PRD (`Produccion_PE` · `192.168.3.87:3201`)** desde el botón **SAP PRD** en la barra superior (se cifra localmente por usuario Windows mediante **DPAPI**).

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.2.2_win-x64.zip`** en una carpeta local o unidad USB/red.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL v4) y `Logs\` aislados dentro de la misma carpeta portable.

---

## Novedades Destacadas de `v1.2.2` (Auditoría Integral)

- **Integridad Relacional SQLite WAL `v4` & Migración MDB Segura:** Sustitución de `INSERT OR REPLACE` por `ON CONFLICT DO UPDATE` (sin cascadas destructivas en reimportaciones), clave primaria compuesta `(id_cotizacion, posicion)` en `detalle_cotizacion`, carga/preservación completa de `pedido_proforma`, asignación FIFO exacta por posición en recepciones multi-línea, correlativos atómicos y lector CSV **RFC-4180** con fallback `Windows-1252`.
- **Seguridad RBAC, Estabilidad WinForms DPI & Rendimiento:** Contador de intentos fallidos atómico en `VerifyLoginAsync`, protección de perfiles sistema y último `SeguridadAdmin`, arranque sin `Application.DoEvents + Thread.Sleep`, sonda UNC no bloqueante (`<= 1,2 s`), reinicio de cursores `BeginPrint` en `DirectPrintService`, caché GDI+ en `AppTheme` y `AutoScaleMode.Dpi` en los `14` formularios (detalle en `docs/AUDITORIA_INTEGRAL.md`).
- **41/41 pruebas automatizadas aprobadas** en `Debug` y `Release` (`0 errores, 0 advertencias`, compilación estricta `WarningLevel=9999` + `TreatWarningsAsErrors=true`).
