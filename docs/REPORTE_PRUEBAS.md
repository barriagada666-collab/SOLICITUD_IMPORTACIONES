# Reporte de pruebas — preparación de Release `1.4.7`

## Validación Dashboard Ejecutivo Modernizado (8 KPIs) y Reordenamiento Lateral (`v1.4.7`)

Entorno: Windows x64, .NET SDK `11.0.101`, `TreatWarningsAsErrors=true`, `AnalysisLevel=latest-recommended`, Inno Setup `7.1.1`.

| Comando / configuración | Resultado |
| --- | --- |
| `dotnet build SolicitudImportaciones.sln -c Debug --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet build SolicitudImportaciones.sln -c Release --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet test SolicitudImportaciones.sln -c Debug --no-build --blame-hang-timeout 180s` | 60 aprobadas, 0 fallidas, 0 omitidas (23 s) |
| `dotnet test SolicitudImportaciones.sln -c Release --no-build --blame-hang-timeout 120s` | 60 aprobadas, 0 fallidas, 0 omitidas (24 s) |
| Pruebas específicas `v1.4.7` (`DashboardResumenKpisModernizadosPorPlantaMesAnioProveedorYTramiteFuncionan`, `SeguridadAdminCrudYModuloProformasUiFuncionanCorrectamente`, `TodosLosFormulariosYBotonesTienenIconoTextoYEventoClickSinSolapamientos`) | Aprobadas en Debug y Release (`Dashboard` 8 KPIs + orden lateral `Informes` -> `Análisis Proformas`) |
| `.\scripts\Build-Release.ps1` (Inno Setup 7 + Portable ZIP) | Instalador (`48,62 MB`) y Portable (`67,86 MB`) generados con `checksums_sha256.txt` |

## Validación Vista Previa Instantánea, Selector de Impresora y Microsoft Print to PDF (`v1.4.6`)

Entorno: Windows x64, .NET SDK `11.0.101`, `TreatWarningsAsErrors=true`, `AnalysisLevel=latest-recommended`, Inno Setup `7.1.1`.

| Comando / configuración | Resultado |
| --- | --- |
| `dotnet build SolicitudImportaciones.sln -c Debug --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet build SolicitudImportaciones.sln -c Release --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet test SolicitudImportaciones.sln -c Debug --no-build --blame-hang-timeout 180s` | 59 aprobadas, 0 fallidas, 0 omitidas (23 s) |
| `dotnet test SolicitudImportaciones.sln -c Release --no-build --blame-hang-timeout 120s` | 59 aprobadas, 0 fallidas, 0 omitidas (23 s) |
| Pruebas específicas `v1.4.6` (`CorporatePrintPreviewDialogRenderizaEnMemoriaYPriorizaMicrosoftPrintToPdf`, `DialogosLayoutNoSolapanControlesHeterogeneosYUsanAutoScaleDpi`) | Aprobadas en Debug y Release (`AutoScaleMode.Dpi`, 0 solapamientos, apertura + renderizado en memoria sin bloqueo de Spooler de red) |
| `.\scripts\Build-Release.ps1` (Inno Setup 7 + Portable ZIP) | Instalador (`48,62 MB`) y Portable (`67,86 MB`) generados con `checksums_sha256.txt` |

## Validación Auditoría Real, Descuentos Históricos y Optimización Proformas (`v1.4.5`)

Entorno: Windows x64, .NET SDK `11.0.101`, `TreatWarningsAsErrors=true`, `AnalysisLevel=latest-recommended`, Inno Setup `7.1.1`.

| Comando / configuración | Resultado |
| --- | --- |
| `dotnet build SolicitudImportaciones.sln -c Debug --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet build SolicitudImportaciones.sln -c Release --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet test SolicitudImportaciones.sln -c Debug --no-build --blame-hang-timeout 180s` | 58 aprobadas, 0 fallidas, 0 omitidas (24 s) |
| `dotnet test SolicitudImportaciones.sln -c Release --no-build --blame-hang-timeout 120s` | 58 aprobadas, 0 fallidas, 0 omitidas (23 s) |
| Pruebas específicas `v1.4.5` (`CalcularTotalesAdmiteDescuentosDeLineaYRechazaDobleNegativo`, `ProformasYExportesConDescuentosDeLineaYPlaceholdersHistoricosFuncionan`) | Aprobadas en Debug y Release |
| Auditoría aislada sobre copia de base real (`1.316` pedidos, `1.321` proformas, `7.910` detalles) | `GetProformasAnalisisAsync`: `84 ms` frío / `59 ms` tibio (`0` errores); carga+cálculo completo `1.316` pedidos: `490 ms` (`0` errores); exportación masiva Excel+PDF `1.321` proformas + `PE-336`/`PE-601`/`PE-953`/`TE-111445`: correcta |
| `.\scripts\Build-Release.ps1` (Inno Setup 7 + Portable ZIP) | Instalador (`48,61 MB`) y Portable (`67,85 MB`) generados con `checksums_sha256.txt` |

## Validación Administración CRUD de Usuarios y Módulo Análisis de Proformas (`v1.4.4`)

Entorno: Windows x64, .NET SDK `11.0.101`, `TreatWarningsAsErrors=true`, `AnalysisLevel=latest-recommended`, Inno Setup `7.1.1`.

| Comando / configuración | Resultado |
| --- | --- |
| `dotnet build SolicitudImportaciones.sln -c Debug --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet build SolicitudImportaciones.sln -c Release --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet test SolicitudImportaciones.sln -c Debug --no-build --blame-hang-timeout 180s` | 57 aprobadas, 0 fallidas, 0 omitidas (19 s) |
| `dotnet test SolicitudImportaciones.sln -c Release --no-build --blame-hang-timeout 120s` | 57 aprobadas, 0 fallidas, 0 omitidas (20 s) |
| Pruebas específicas `v1.4.4` (`UsuariosCrudCompletoYAnalisisProformasConExportesFuncionan`, `SeguridadAdminCrudYModuloProformasUiFuncionanCorrectamente`) | Aprobadas en Debug y Release |
| `.\scripts\Build-Release.ps1` (Inno Setup 7 + Portable ZIP) | Instalador (`48,61 MB`) y Portable (`67,85 MB`) generados con `checksums_sha256.txt` |

## Validación CRUD completo, 3 decimales y DE/PARA/CC (v1.4.0)

Entorno: Windows x64, .NET SDK `11.0.101`, `TreatWarningsAsErrors=true`, `AnalysisLevel=latest-recommended`.

| Comando / configuración | Resultado |
| --- | --- |
| `dotnet build SolicitudImportaciones.sln -c Debug --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet test SolicitudImportaciones.sln -c Debug --blame-hang-timeout 30s` | 55 aprobadas, 0 fallidas, 0 omitidas (18 s) |
| `dotnet test SolicitudImportaciones.sln -c Release --blame-hang-timeout 30s` | 55 aprobadas, 0 fallidas, 0 omitidas (19 s) |
| Pruebas específicas `v1.4.0` (`TE-111445`, catálogo `ITEM`, `DE/PARA/CC`, UI 3 decimales) | Aprobadas en Debug y Release |

## Validación del importador Access/SQLite (v1.3.5)

Entorno: Windows x64, .NET SDK `11.0.101`/runtime `11.0.1`, Node.js `v26.15.0` como herramienta auxiliar (sin dependencias Node en el proyecto), ACE 16 OLE DB x86 e Inno Setup `7.1.1`.

| Comando / configuración | Resultado |
| --- | --- |
| `dotnet restore SolicitudImportaciones.sln` | Correcto; paquetes de la solución restaurados |
| Suite completa Debug | 51 aprobadas, 0 fallidas, 0 omitidas |
| Suite completa Release | 51 aprobadas, 0 fallidas, 0 omitidas |
| Importación MDB real → SQLite temporal aislada | Correcta; conteos conciliados, historial `COMPLETADA`, `quick_check=ok`, cero violaciones FK y origen sin cambios |
| Publicación self-contained x64 + compilación Inno Setup 7 | Correctas en rutas temporales; ZIP portable con `portable.flag` y sin archivos MDB/ACCDB/UDL/SQLite |

Las omisiones se desglosan en los avisos por snapshots de consulta no migrables, filas de tablas migrables que no se pudieron mapear y relaciones padre inválidas. El MDB, las filas de negocio y las métricas por tabla no se incluyeron en el repositorio ni en los artefactos. No se instaló ni ejecutó la aplicación sobre la base productiva.

## Reparaciones Access/SQLite y captura de errores (v1.3.4)

Validación ejecutada con .NET SDK `11.0.100`; Node.js `v26.15.0` se usó como herramienta auxiliar para una inspección estática de los archivos modificados. Los builds y las suites Debug/Release se repitieron después del último ajuste de código.

| Comando / configuración | Resultado |
| --- | --- |
| `dotnet build SolicitudImportaciones.sln -c Debug --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet build SolicitudImportaciones.sln -c Release --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet test SolicitudImportaciones.sln -c Debug --no-build` | 49 aprobadas, 0 fallidas, 0 omitidas |
| `dotnet test SolicitudImportaciones.sln -c Release --no-build` | 49 aprobadas, 0 fallidas, 0 omitidas |
| Pruebas focalizadas de logger, migración y settings | 11 aprobadas, 0 fallidas, 0 omitidas |

Las pruebas nuevas verifican archivos de error por fecha/categoría con credenciales redactadas, fuente Access inválida y error sintético de proveedor registrados como `FALLIDA`, conteos de filas omitidas y rollback completo de una transacción SQLite cuando falla un pedido.

## Publicación v1.3.4

La Release se publicó desde `main` tras la integración de las PR #3 y #4. Workflow: https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/actions/runs/48837708866

Commit publicado: `13956897c3b061d3b1e15bbf08ccac4e8ee100af`<br>
Release: https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.3.4

| Artefacto | Tamaño | SHA-256 |
| --- | ---: | --- |
| `SolicitudImportaciones_Setup_v1.3.4_x64_SelfContained.exe` | 50.910.023 bytes | `487a26b966f10b74ae6bbe19dcf182b02dfc09702124f02fa89c55e934c82e2f` |
| `SolicitudImportaciones_Portable_v1.3.4_win-x64.zip` | 71.046.955 bytes | `ec6fd174da92c489ef264a8662edd5de0fc6746c4e8184a9fd150876b3cda21d` |

El paquete portable descargado contiene 307 entradas, incluye `portable.flag` y no contiene `.mdb`, `.accdb`, `.udl` ni archivos `legacy`. Los dos assets fueron descargados y sus digests coinciden con el manifiesto publicado por GitHub. No se abrió un MDB real ni se ejecutó el instalador en una máquina de usuario.

La versión auxiliar disponible de Node.js fue `v26.14.0`; no estuvo disponible `v26.15.0` en esta máquina. Node no se incorporó como runtime de la aplicación.

No se abrió un MDB real: ACE/Jet OLE DB no se validó en una máquina con el proveedor instalado. Se encontró `ISCC.exe` 7.1.1 en la instalación local del usuario. En una carpeta temporal se generaron y verificaron un instalador y un ZIP portable; el instalador compiló, y el ZIP contenía 308 entradas, `portable.flag` y no incluía MDB/ACCDB, UDL ni entradas heredadas. Tamaños: instalador 50.786.758 bytes y ZIP 95.654.717 bytes. Los artefactos temporales se eliminaron tras verificarlos; no se conservaron sus hashes y no son una publicación. No se ejecutó el instalador. La validación no incluyó la extracción real desde Access.

## Resultados de la Release publicada v1.3.3

La suite de la Release v1.3.3 cubría lógica de dominio y seguridad, persistencia SQLite, importación/exportación, flujos funcionales/concurrencia y controles de interfaz.

## Límite de la validación Access en v1.3.4 (resuelto en v1.3.5)

En la versión 1.3.4 las pruebas inyectaban tablas y filas sintéticas después de la extracción, sin abrir un archivo `.mdb`. Esa limitación se resolvió en la validación 1.3.5 descrita al inicio de este reporte, usando ACE/OLE DB x86 sobre un origen en solo lectura y persistencia exclusivamente en SQLite temporal aislada.

## Artefactos de distribución

`scripts/Build-Release.ps1` completó restore, compilación Debug/Release, pruebas Release y generación local con Inno Setup 7.1.1. El workflow publicó la [Release v1.3.3](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.3.3):

| Artefacto | Tamaño | SHA-256 |
| --- | ---: | --- |
| `SolicitudImportaciones_Setup_v1.3.3_x64_SelfContained.exe` | 50.884.564 bytes | `99bf1001fd46fae4f9e6400b04ae42a4b3c402677d94d96c1a0551f8a1bcf633` |
| `SolicitudImportaciones_Portable_v1.3.3_win-x64.zip` | 71.039.110 bytes | `9acb0a2a7b4a4b6beabb40d30ac837fd30f5d2bbe73839adf15c20fd33f26ab9` |

El manifiesto SHA-256 descargado de GitHub coincide con los digests reportados para ambos assets. El ZIP contiene 307 entradas, `portable.flag` y los ensamblados de la aplicación con los mismos hashes que el staging; no incluye MDB/ACCDB, UDL ni contenido `legacy`. El sondeo del staging portable confirmó `PortableMode=True`; el binario se probó con una base sintética temporal y respondió `JournalMode=wal; QuickCheck=ok`. No se ejecutó el instalador ni se probó extracción desde MDB real. Workflow exitoso: https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/actions/runs/48818520873. El run anotó la deprecación no bloqueante de Node.js 20 para `actions/checkout@v4` y `actions/setup-dotnet@v4`.
