# Auditoría del repositorio

## Estado de esta revisión

Se revisó el árbol de trabajo de la rama de auditoría para preparar la versión `1.3.3`. La revisión combinó inventario y búsquedas estáticas sobre los 116 archivos rastreados y 60 archivos C#, con lectura directa de las áreas de seguridad, migración Access, persistencia, interfaz de migración, proyectos, empaquetado, workflows y documentación. No fue una lectura manual línea por línea de todos los archivos.

La corrección del importador y las validaciones descritas abajo están completadas. La Release `v1.3.3` se publicó en GitHub; la extracción contra un archivo MDB real no se probó.

## Plataforma y alcance

- C# / .NET 11, WinForms x64, SQLite en modo WAL.
- Cinco proyectos de solución: `Domain`, `Application`, `Infrastructure`, `Desktop` y `Tests`; más el generador de recursos del instalador.
- Revisión de configuración .NET/NuGet, scripts PowerShell, workflows CI/release, instalador Inno Setup y documentación de usuario/desarrollo.
- Revisión estática de duplicados exactos y patrones como `TODO`/`FIXME`, `NotImplementedException`, capturas vacías y llamadas bloqueantes.

## Hallazgos y cambios de esta rama

| Área | Cambio |
| --- | --- |
| Importación Access | Se detectó que un archivo extraído sin `ITEM`, `PEDIDOS` o `DETALLE_PEDIDO` podía continuar con colecciones vacías y aparentar una migración completada. Ahora se valida la presencia de esas tablas núcleo antes de mapear o persistir; tablas migrables opcionales ausentes se informan como advertencias. |
| Pruebas de importación | Se añadió un punto de inyección interno para usar fixtures sintéticos y probar tanto el rechazo de una fuente incompleta como el mapeo y persistencia de un lote de migración. |
| Seguridad | `VerifyPassword` rechaza contraseñas mayores a 256 caracteres y salt/hash con tamaños no admitidos antes de ejecutar PBKDF2; se añadieron regresiones. |
| Release | Se fijó Inno Setup 7.1.1 con verificación SHA-256, se validan versión/tag y la rama para ejecución manual, y el empaquetador regenera los recursos de versión sin borrar instaladores/ZIP históricos. |
| Publicación de fuentes | `.gitattributes` excluye del archivo fuente de Release el material `legacy`, el informe de base heredada y el checksum generado. Esto no elimina dichos archivos del historial Git. |

## Validación observada

| Comprobación | Resultado |
| --- | --- |
| Build Debug | Correcto, 0 advertencias y 0 errores |
| Build Release | Correcto, 0 advertencias y 0 errores |
| Tests Debug | 45/45 aprobados |
| Tests Release | 45/45 aprobados |
| GitHub Release | [v1.3.3](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.3.3), publicada por workflow exitoso |
| Setup publicado | 50.884.564 bytes; SHA-256 `99bf1001fd46fae4f9e6400b04ae42a4b3c402677d94d96c1a0551f8a1bcf633` |
| ZIP publicado | 71.039.110 bytes; SHA-256 `9acb0a2a7b4a4b6beabb40d30ac837fd30f5d2bbe73839adf15c20fd33f26ab9` |
| Hashes | El manifiesto descargado de Release coincide con los digests de ambos assets informados por GitHub |
| Sondeo portable/SQLite | `PortableMode=True`; SQLite WAL y `QuickCheck=ok` en una base sintética temporal |
| Extracción desde MDB/ACE real | No probada; no se dispone de un entorno ACE funcional ni de un MDB sintético de prueba |

Los tests sintéticos verifican el camino de validación, mapeo y persistencia, pero no sustituyen una prueba de extracción real a través de OLE DB. No se usaron datos productivos.
GitHub Actions anotó una deprecación no bloqueante de Node.js 20 para `actions/checkout@v4` y `actions/setup-dotnet@v4`; todos los pasos del workflow terminaron correctamente.

## Límites

- No se hizo revisión manual línea por línea de los 116 archivos ni inspección visual manual de cada formulario en distintas resoluciones/DPI.
- No se midieron CPU, memoria ni tiempos de inicio con un perfilador.
- La ejecución del instalador no se probó; se verificó la compilación, el contenido del ZIP y el sondeo de la distribución portable.
- Workflow de Release: https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/actions/runs/48818520873
- Tag de Release: commit `ec8d2cd1cad39305d50324b82a65a74a90f19745`.
