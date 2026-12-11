# Reporte de pruebas — rama `1.3.3`

## Compilación y pruebas automatizadas

Validación ejecutada después de los cambios al importador:

| Comando / configuración | Resultado |
| --- | --- |
| `dotnet build SolicitudImportaciones.sln -c Debug --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet build SolicitudImportaciones.sln -c Release --no-restore` | Correcto; 0 advertencias, 0 errores |
| `dotnet test SolicitudImportaciones.sln -c Debug --no-build` | 45 aprobadas, 0 fallidas, 0 omitidas |
| `dotnet test SolicitudImportaciones.sln -c Release --no-build` | 45 aprobadas, 0 fallidas, 0 omitidas |

La suite cubre lógica de dominio y seguridad, persistencia SQLite, importación/exportación, flujos funcionales/concurrencia y controles de interfaz. Se añadieron dos pruebas focalizadas del importador Access:

1. Una fuente sin las tablas esenciales `ITEM`, `PEDIDOS` y `DETALLE_PEDIDO` se rechaza antes de persistir, evitando un falso estado de migración completada.
2. Un lote sintético válido valida el mapeo y la persistencia de ítems, grupos, destinos, costos, cotización, pedido, proformas y recepciones.

## Límites de la validación Access

Las pruebas inyectan tablas y filas sintéticas después de la extracción. No ejecutan ACE/OLE DB ni abren un archivo `.mdb`; la extracción real no se ha validado en este entorno. Se necesita un MDB sintético y una máquina con el proveedor Access Database Engine correctamente instalado y registrado para comprobar esa capa. No se usaron ni publicaron datos productivos.

## Artefactos de distribución

`scripts/Build-Release.ps1` completó restore, compilación Debug/Release, pruebas Release y generación de los paquetes con Inno Setup 7.1.1:

| Artefacto | Tamaño | SHA-256 |
| --- | ---: | --- |
| `SolicitudImportaciones_Setup_v1.3.3_x64_SelfContained.exe` | 50.892.006 bytes | `cc92c4aefd843dc3832124e8b8e61c6f8538057d59bd5487815a6296aafd5497` |
| `SolicitudImportaciones_Portable_v1.3.3_win-x64.zip` | 71.039.189 bytes | `c0de40151f1e583c32f1fdb7798ef29d2beb4fe36bf7893cf28b6aa50e05a1dd` |

El manifiesto SHA-256 coincide con ambos archivos. El ZIP contiene 307 entradas, `portable.flag` y los ensamblados de la aplicación con los mismos hashes que el staging; no incluye MDB/ACCDB, UDL ni contenido `legacy`. El sondeo del staging portable confirmó `PortableMode=True`; el binario se probó con una base sintética temporal y respondió `JournalMode=wal; QuickCheck=ok`. No se ejecutó el instalador ni se probó extracción desde MDB real. Los hashes identifican los paquetes locales; no prueban una publicación en GitHub.
