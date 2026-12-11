# Guía de Compilación, Pruebas y Despliegue (.NET 11 + Inno Setup 7)

## 1. Requisitos del Entorno de Desarrollo

- **Windows 10 / 11 x64**
- **.NET 11 SDK** (`11.0.100` o superior, fijado en `global.json`)
- **Inno Setup 7** (`ISCC.exe`, p. ej. `7.1.1`) para generar el instalador corporativo
- **Opcional para migración Access en vivo:** Microsoft Access Database Engine (`ACE.OLEDB.16.0` o `Jet.OLEDB.4.0` 32/64 bits)

> El **equipo del usuario final NO requiere** tener instalado .NET 11, Microsoft Excel ni Access Database Engine para operar el instalador Self-Contained o el paquete Portable (salvo si el propio usuario decide ejecutar migraciones OLE DB contra archivos `.mdb` físicos heredados).

### Registros locales

- En instalación normal, los registros se guardan bajo `{carpeta de instalación}\Logs`; los errores se separan por fecha y categoría en `Logs\Errors\yyyy-MM-dd\<módulo>_<operación>.log`.
- En modo portable, la carpeta es `Logs\` junto al ejecutable. Los archivos diarios se conservan 14 días; la aplicación intenta una copia de respaldo en `%LocalAppData%\Cambiaso\SolicitudImportaciones\Logs` si no puede escribir en la ruta principal.
- Un fallo de importación Access se registra como `FALLIDA` en el historial SQLite y no se presenta como migración completada. El mensaje de error muestra la ruta del registro detallado.
- Las acciones no controladas de la interfaz principal muestran la ruta exacta del archivo de error junto al mensaje de excepción.
- La importación MDB requiere un proveedor ACE/Jet OLE DB de la arquitectura disponible (x64 nativo o x86 vía SysWOW64); el proveedor no se distribuye con el instalador. Si falta, el diagnóstico muestra los proveedores probados y el fallo no modifica datos del lote en SQLite.

---

## 2. Regenerar Recursos Gráficos y Compilar la Solución

```powershell
# 1. Regenerar iconos, wordmark corporativo y banners Inno Setup desde installer/assets/cambiaso_brand_source.png
dotnet run --project installer/AssetBuilder/AssetBuilder.csproj -c Release -- installer/assets v1.3.4

# 2. Restaurar, compilar Debug y Release (0 advertencias, 0 errores) y ejecutar pruebas
dotnet restore SolicitudImportaciones.sln
dotnet build SolicitudImportaciones.sln -c Debug --no-restore
dotnet build SolicitudImportaciones.sln -c Release --no-restore
dotnet test SolicitudImportaciones.sln -c Release --no-build --blame-hang-timeout 30s
```

---

## 3. Script Automatizado de Publicación y Empaquetado

Ejecute en **PowerShell 7 (`pwsh`)** desde la raíz del repositorio:

```powershell
.\scripts\Build-Release.ps1
```

Este script ejecuta de forma determinista:
1. Resolución automática del SDK **.NET 11** y compilador **Inno Setup 7 (`ISCC.exe`)**.
2. Compilación limpia en **Debug** y **Release** con `TreatWarningsAsErrors=true`.
3. Ejecución completa de las **49 pruebas automatizadas** en `Release`.
4. Publicación `dotnet publish -c Release -r win-x64 --self-contained true`.
5. Compilación de **`Instalador\SolicitudImportaciones_Setup_v1.3.4_x64_SelfContained.exe`** (el asistente consulta la ruta de destino predeterminada en `C:\Temp\SolicitudImportaciones\`).
6. Empaquetado portable con bandera **`portable.flag`** en **`Instalador\SolicitudImportaciones_Portable_v1.3.4_win-x64.zip`**.
7. Generación de **`Instalador\checksums_sha256.txt`**.

---

## 4. Verificación en Línea de Comandos (Diagnóstico y Soporte)

El ejecutable `SolicitudImportaciones.exe` soporta banderas CLI de mantenimiento:

- `--probe-db [<ruta_db>]`: Verifica integridad de ruta, crea esquema WAL v3 si no existe y reporta `PRAGMA journal_mode` + `PRAGMA quick_check`.
- `--verify-portable`: Reporta si `portable.flag` está activo y muestra rutas de configuración, base y logs.
- `--audit-mdb <ruta_mdb>`: Ejecuta auditoría no destructiva de `BDPañol.mdb` por consola.
- `--import-mdb <ruta_mdb> [<ruta_sqlite>]`: Migra en lote un archivo Access hacia SQLite WAL v3.
- `--capture-screenshots <carpeta_salida> [<ruta_sqlite>]`: Captura imágenes PNG de los **8** módulos y diálogos (`Login` y `EntityPreviewDialog`) usando una cuenta autenticada.

Los comandos `--audit-mdb`, `--import-mdb` y `--capture-screenshots` requieren que el proceso reciba `SOLICITUD_IMPORTACIONES_ADMIN_USER` y `SOLICITUD_IMPORTACIONES_ADMIN_PASSWORD`. Inyecte estos valores desde un gestor de secretos; no los guarde en scripts versionados ni en argumentos de línea de comandos.
