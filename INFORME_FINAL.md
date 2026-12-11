# Informe final de auditoría

## Estado inicial

- Repositorio `barriagada666-collab/SOLICITUD_IMPORTACIONES`, rama `main` sincronizada con `origin` en `52b79d5` (`v1.3.1`).
- Árbol de trabajo con cambios locales preexistentes en 19 archivos y 2 diálogos nuevos sin seguimiento. Se conservaron.
- Entorno sin SDK .NET 11 instalado y sin fuentes NuGet configuradas; `gh` no disponible.
- Riesgo crítico detectado: la inicialización creaba un administrador con contraseña fija conocida.

## Archivos revisados

Se inspeccionaron la solución completa, los 5 `.csproj`, `Directory.Build.props`, `global.json`, `NuGet` local, workflows CI/release, `scripts/Build-Release.ps1`, instalador Inno Setup, README, CHANGELOG, documentación de arquitectura/auditoría y 60 archivos `.cs` fuente en busca de duplicados, código muerto y patrones de riesgo.

## Errores encontrados y reparados

1. **Contraseña administrativa fija en bases nuevas** → eliminada; alta inicial segura y transaccional.
2. **Clave heredada sin rotación obligatoria** → migración v7 marca cambio obligatorio.
3. **Credenciales incrustadas en CLI** → variables de entorno requeridas.
4. **Sincronización de catálogo sin permiso `EditarMaestroItems`** → control por permiso y prueba de regresión.
5. **`HashPassword` sin política de complejidad ni límite** → validación aplicada.
6. **Expectativa de test de formato desactualizada** → corregida a 3 decimales.
7. **CA1068 por parámetro tras `CancellationToken`** → sobrecargas con el token al final.

## Optimizaciones aplicadas

- Sin dependencias eliminadas: todas las declaradas son usadas por los módulos existentes.
- Sin duplicados exactos de código fuente.
- Sin supresión de analizadores ni de advertencias.
- Se evitó repetir restore/build/tests idénticos: tras cada corrección se reejecutó la validación completa.

## Dependencias conservadas

`ClosedXML 0.105.1`, `iTextSharp.LGPLv2.Core 3.8.8`, `Microsoft.Data.Sqlite 11.0.0`, `System.Data.OleDb 11.0.0`; en pruebas, `Microsoft.NET.Test.Sdk 17.13.0`, `xunit 2.9.3`, `xunit.runner.visualstudio 3.1.0` y `coverlet.collector 6.0.4`.

## Formularios y módulos verificados

La suite UI en STA instancia los formularios/diálogos, incluido el nuevo `FirstAdminSetupDialog`, y recorre los 8 módulos de `MainForm` verificando botones con icono/texto/evento, menús contextuales, ausencia de solapamientos, navegación cruzada, impresión GDI+, DPI y RBAC (Visor, Planificador, Bodega). La suite funcional cubre CRUD, moderación, importación/exportación y concurrencia.

## Resultados de compilación y pruebas

| Comprobación | Resultado |
| --- | --- |
| Build Debug | **0 advertencias, 0 errores** |
| Build Release | **0 advertencias, 0 errores** |
| Tests Debug | **43/43 aprobados** |
| Tests Release | **43/43 aprobados** |
| Vulnerabilidades NuGet | Ninguna reportada |
| Checksums de artefactos v1.3.1 | Verificados, coinciden |

## Advertencias restantes

Ninguna advertencia de compilación. Limitaciones no cubiertas: validación visual manual en múltiples resoluciones/DPI, perfilado de recursos y migración sobre una copia de datos productivos reales.

## Consumo de recursos medido

No se capturaron métricas de RAM/CPU ni tiempos de inicio con un perfilador. No se declaran cifras no medidas. La suite completa tarda ~8 s en este entorno.

## Versión final

- **Versión:** `v1.3.2`, publicada el 11-12-2026.
- **Commit y tag:** `926bb73` / tag anotado `v1.3.2`, fusionado en `main` (fast-forward) y verificado en el remoto.
- **Repositorio:** https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES
- **GitHub Release:** https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.3.2
- **Workflow de release (exitoso):** https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/actions/runs/48804025343
- **CI en `main` (exitoso):** https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/actions/runs/48803688716

## Archivos publicados (verificados)

| Artefacto | SHA-256 |
| --- | --- |
| `SolicitudImportaciones_Setup_v1.3.2_x64_SelfContained.exe` (50.901.198 bytes) | `4f9ae061ed1f663be07288c60d9d497834bd86908ea40376160d8290a92a6d7d` |
| `SolicitudImportaciones_Portable_v1.3.2_win-x64.zip` (71.038.167 bytes) | `7ec006f439504b99991e107e504d399551465b8132f260f5625856cc2764ff0f` |
| `checksums_sha256.txt` | `8102b0af01fc6f30145f0985aa2b2a4e006a7f6615c0793844db4f5c820cf194` |
| `README-v1.3.2.md` | `6b9916845f71e21dffd181f0459bbcd49afbf6b2ba71ae5b406eac9401ded1b8` |

Los dos hashes de los binarios coinciden con los digests SHA-256 informados por la API de GitHub para los assets de la release.
