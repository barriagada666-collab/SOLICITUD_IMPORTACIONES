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

`scripts/Build-Release.ps1` completó restore, compilación Debug/Release, pruebas Release y generación local con Inno Setup 7.1.1. El workflow publicó la [Release v1.3.3](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.3.3):

| Artefacto | Tamaño | SHA-256 |
| --- | ---: | --- |
| `SolicitudImportaciones_Setup_v1.3.3_x64_SelfContained.exe` | 50.884.564 bytes | `99bf1001fd46fae4f9e6400b04ae42a4b3c402677d94d96c1a0551f8a1bcf633` |
| `SolicitudImportaciones_Portable_v1.3.3_win-x64.zip` | 71.039.110 bytes | `9acb0a2a7b4a4b6beabb40d30ac837fd30f5d2bbe73839adf15c20fd33f26ab9` |

El manifiesto SHA-256 descargado de GitHub coincide con los digests reportados para ambos assets. El ZIP contiene 307 entradas, `portable.flag` y los ensamblados de la aplicación con los mismos hashes que el staging; no incluye MDB/ACCDB, UDL ni contenido `legacy`. El sondeo del staging portable confirmó `PortableMode=True`; el binario se probó con una base sintética temporal y respondió `JournalMode=wal; QuickCheck=ok`. No se ejecutó el instalador ni se probó extracción desde MDB real. Workflow exitoso: https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/actions/runs/48818520873. El run anotó la deprecación no bloqueante de Node.js 20 para `actions/checkout@v4` y `actions/setup-dotnet@v4`.
