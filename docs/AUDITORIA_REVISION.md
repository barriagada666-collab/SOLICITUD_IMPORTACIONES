# Revisión de seguridad y calidad

## Resumen

La rama `1.3.3` incorpora validación de integridad para el importador Access, límites de entrada para verificación PBKDF2 y controles más reproducibles en el flujo de Release. La compilación y las pruebas pasan en Debug y Release; la Release `v1.3.3` se publicó tras un workflow exitoso. La lectura real de MDB no está confirmada.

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
- Setup publicado: 50.884.564 bytes; SHA-256 `99bf1001fd46fae4f9e6400b04ae42a4b3c402677d94d96c1a0551f8a1bcf633`.
- ZIP portable publicado: 71.039.110 bytes; SHA-256 `9acb0a2a7b4a4b6beabb40d30ac837fd30f5d2bbe73839adf15c20fd33f26ab9`; 307 entradas, sin datos Access/legacy y con ensamblados coincidentes con el staging.
- Manifiesto SHA-256 descargado de GitHub coincide con los digests de ambos assets.
- Sondeo del binario portable: `PortableMode=True`; base sintética temporal verificada en WAL con `QuickCheck=ok`.
- Pruebas de importación: fixture sintético para fuente incompleta y fixture válido que cubre mapeo/persistencia.
- No se ejecutó importación desde un MDB real: ACE/OLE DB no está disponible en este entorno. No se usaron datos productivos.

## Limitaciones y estado de publicación

No se hizo validación visual manual exhaustiva ni perfilado de recursos. La ejecución del instalador no se probó. GitHub Actions reportó una advertencia no bloqueante por la futura retirada de Node.js 20 en `actions/checkout@v4` y `actions/setup-dotnet@v4`; el job finalizó correctamente. Release: https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.3.3. Workflow: https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/actions/runs/48818520873.
