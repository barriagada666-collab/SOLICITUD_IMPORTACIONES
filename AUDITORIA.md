# Auditoría integral del repositorio

**Fecha:** 11-12-2026  
**Rama base:** `main` @ `52b79d5` (`v1.3.1`)  
**Estado final:** compila y pasa todas las pruebas; **`v1.3.2` publicada** con instalador, portable y checksums verificados.

## 1. Plataforma y estructura

- **Lenguaje/framework:** C# sobre .NET 11, WinForms (`net11.0-windows`), bibliotecas `net11.0`.
- **SDK:** `global.json` fija `11.0.100` con `rollForward: latestFeature`. El entorno solo tenía SDK .NET 10; se instaló el SDK 11 oficial en una carpeta temporal de OpenCode para validar, sin cambiar `global.json`.
- **Solución:** 5 proyectos (`Domain`, `Application`, `Infrastructure`, `Desktop`, `Tests`) más `installer/AssetBuilder`.
- **Persistencia:** SQLite en WAL; esquema interno migrado hasta v7.
- **Scripts/workflows:** `scripts/Build-Release.ps1`, CI y release de GitHub Actions; instalador Inno Setup 7.

## 2. Hallazgos corregidos

| Área | Hallazgo | Corrección |
| --- | --- | --- |
| Seguridad | Base nueva con administrador y contraseña fija conocida. | Se eliminó el sembrado; alta inicial desde `FirstAdminSetupDialog` con validación, transacción serializable, PBKDF2 y auditoría. |
| Seguridad | Cuenta heredada `barriagada` podía conservar la clave publicada. | Migración v7 no destructiva que fuerza el cambio de clave. |
| Seguridad | CLI de auditoría/importación/captura con autenticación incrustada. | Variables de entorno obligatorias y error controlado si faltan. |
| Permisos | La sincronización del catálogo maestro se ejecutaba sin exigir `EditarMaestroItems`. | Sincronización condicionada por permiso en el servicio de aplicación y prueba de regresión. |
| Validación | `HashPassword` no aplicaba la política de complejidad ni un máximo de longitud. | Valida complejidad y límite de 256 caracteres. |
| Calidad | Un test esperaba 2 decimales mientras el exportador usa hasta 3. | Expectativa corregida. |
| Diseño | Parámetro nuevo después de `CancellationToken` (CA1068). | Sobrecargas con el token siempre al final; sin suprimir analizadores. |
| Entorno | NuGet sin fuentes configuradas (`NU1100`). | Restore con fuente explícita NuGet.org, sin tocar la configuración global. |

## 3. Optimizaciones y limpieza

- No se eliminaron dependencias: `ClosedXML`, `iTextSharp.LGPLv2.Core`, `Microsoft.Data.Sqlite` y `System.Data.OleDb` son necesarias para exportación, persistencia y migración; las de pruebas son las del runner xUnit.
- Se revisaron duplicados exactos entre los 60 archivos `.cs` fuente: ninguno.
- Se revisaron `TODO`/`FIXME`, `NotImplementedException`, `catch {}` vacíos y llamadas bloqueantes: no se encontraron casos nuevos en el código fuente, salvo el arranque CLI deliberado (`GetAwaiter().GetResult()` en `Main`) y `DoEvents` acotado al modo `--capture-screenshots`.
- Los cambios locales preexistentes de la rama (precisión a 3 decimales, DE/PARA/CC, nuevos diálogos, sincronización de catálogo) se conservaron y se validaron con la suite completa.

## 4. Validación

```text
dotnet build -c Debug   -> 0 advertencias, 0 errores
dotnet build -c Release -> 0 advertencias, 0 errores
dotnet test  -c Debug   -> 43/43 aprobadas
dotnet test  -c Release -> 43/43 aprobadas
dotnet list package --vulnerable --include-transitive -> sin paquetes vulnerables
```

Se usó `--blame-hang-timeout 30s` para acotar bloqueos. La release v1.3.2 se generó en GitHub Actions y sus SHA-256 se verificaron contra los digests de la API de GitHub. Los artefactos v1.3.1 anteriores quedan como históricos.

## 5. Alcance no cubierto

- Validación visual manual de todos los formularios en distintas resoluciones/DPI.
- Perfilado de RAM/CPU; no se dispone de métricas medidas.
- Migración v7 sobre una copia de una base productiva real.

## Publicación

- `v1.3.2` publicada en GitHub: https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.3.2
- Workflow de release exitoso: https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/actions/runs/48804025343
