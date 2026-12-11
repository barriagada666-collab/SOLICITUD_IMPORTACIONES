# Release v1.3.6 — Solicitud de Importaciones

**Versión:** `v1.3.6`<br>
**Fecha de Lanzamiento:** `11-12-2026`<br>
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones<br>
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

---

## Paquetes de Distribución

Los artefactos se generan automáticamente por GitHub Actions al publicar el tag `v1.3.6`:

| Artefacto | Tipo |
| :--- | :--- |
| **`SolicitudImportaciones_Setup_v1.3.6_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) |
| **`SolicitudImportaciones_Portable_v1.3.6_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.3.6_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.3.6_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador: el asistente preguntará siempre la carpeta de destino (por defecto **`C:\Temp\SolicitudImportaciones\`**), sin requerir permisos de administrador elevados.
4. **Alta inicial:** en una base nueva, cree el primer administrador con usuario y contraseña propios. No existe credencial predeterminada. En bases existentes, la primera entrada después de actualizar solicita cambiar la clave de la cuenta heredada `barriagada`.

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.3.6_win-x64.zip`** en una carpeta local o unidad USB/red con permiso de escritura.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL) y `Logs\` dentro de la carpeta portable.

---

## Novedades Destacadas de `v1.3.6`

- **Edición completa de líneas PE/TE:** doble clic o menú contextual para cambiar N°, códigos, denominación, destino, proforma, cantidad, valor y moneda; reordenamiento y guardado transaccional en SQLite.
- **Alta inicial segura** con asistente y migración no destructiva que exige rotar la clave heredada.
- **DE / PARA / CC editable por solicitud**, edición completa de líneas de pedido y de cotizaciones (reordenar/duplicar).
- **Precisión de 3 decimales** en cálculos, grillas, Excel, PDF e impresión.
- **Importación Access/SQLite robusta:** diagnóstico de proveedor x64/x86, registro explícito de intentos fallidos, conteos de filas leídas/aplicadas/omitidas y rollback transaccional ante errores.
- **Errores categorizados:** registros diarios con redacción de credenciales, fallback seguro y referencia en la UI; las pruebas cubren fixtures sintéticos, no una extracción MDB real con ACE/OLE DB.
- **Sincronización de catálogo** solo con permiso `EditarMaestroItems`.
- **Empaquetado reproducible y más seguro:** Inno Setup 7.1.1 verificado por SHA-256; publicación manual limitada a `main` y tag validado contra `VERSION.txt`.
- **52/52 pruebas automatizadas** aprobadas en `Debug` y `Release`; `0` advertencias y `0` errores con `WarningLevel=9999` y `TreatWarningsAsErrors=true`.

Consulte el [CHANGELOG completo](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/blob/main/CHANGELOG.md) y la [auditoría](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/blob/main/AUDITORIA.md).
