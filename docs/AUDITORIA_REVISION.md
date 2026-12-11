# Revisión de seguridad y calidad

## Resumen

La rama `1.3.3` incorpora validación de integridad para el importador Access, límites de entrada para verificación PBKDF2 y controles más reproducibles en el flujo de Release. La compilación y las pruebas pasan en Debug y Release; el Setup y el ZIP se generaron y verificaron localmente. La lectura real de MDB no está confirmada.

## Hallazgos de esta revisión

| Prioridad | Hallazgo | Acción |
| --- | --- | --- |
| Alta | El importador podía continuar si faltaban tablas esenciales tras la extracción y tratar colecciones vacías como un lote migrable. | Rechaza la fuente si falta `ITEM`, `PEDIDOS` o `DETALLE_PEDIDO`. Las tablas opcionales ausentes se reportan como advertencias. |
| Media | `VerifyPassword` recibía entradas de tamaño no acotado y no validaba el tamaño de salt/hash antes de PBKDF2. | Se limita la contraseña a 256 caracteres y se validan longitudes antes de derivar el hash; hay regresiones unitarias. |
| Calidad de Release | La herramienta Inno Setup y la selección de ref/tag necesitaban verificaciones explícitas. | La acción fija Inno Setup 7.1.1 por SHA-256 y valida versión/tag; el dispatch manual se restringe a `main`. |

Las correcciones de seguridad existentes para alta inicial de administrador, rotación de credencial heredada, credenciales de comandos CLI y permisos de catálogo se conservan en la rama; no se reabrieron ni se volvieron a verificar exhaustivamente en esta revisión.

## Cobertura y pruebas

- Alcance: inventario de 116 archivos rastreados y 60 archivos C#; búsquedas estáticas y lectura directa de seguridad, importación, persistencia, UI relevante, proyectos, empaquetado, workflows y documentación. No fue una lectura línea por línea de todo el repositorio.
- Build Debug y Release: 0 advertencias, 0 errores.
- Tests Debug y Release: 45/45 aprobados en cada configuración.
- Setup Inno Setup 7.1.1: 50.892.006 bytes; SHA-256 `cc92c4aefd843dc3832124e8b8e61c6f8538057d59bd5487815a6296aafd5497`.
- ZIP portable: 71.039.189 bytes; SHA-256 `c0de40151f1e583c32f1fdb7798ef29d2beb4fe36bf7893cf28b6aa50e05a1dd`; 307 entradas, sin datos Access/legacy y con ensamblados coincidentes con el staging.
- Sondeo del binario portable: `PortableMode=True`; base sintética temporal verificada en WAL con `QuickCheck=ok`.
- Pruebas de importación: fixture sintético para fuente incompleta y fixture válido que cubre mapeo/persistencia.
- No se ejecutó importación desde un MDB real: ACE/OLE DB no está disponible en este entorno. No se usaron datos productivos.

## Limitaciones y estado de publicación

No se hizo validación visual manual exhaustiva ni perfilado de recursos. La ejecución del instalador no se probó. Este informe no declara commit, push ni Release de `1.3.3`.
