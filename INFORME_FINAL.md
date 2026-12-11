# Informe de auditoría y validación

## Alcance

La revisión se realizó sobre la rama de trabajo destinada a `1.3.3`. Se inspeccionó el inventario de 116 archivos rastreados y 60 archivos C# mediante búsquedas estáticas, y se leyeron directamente componentes de seguridad, importación/persistencia, UI de migración, proyectos, empaquetado, workflows y documentación. No se afirma una inspección manual línea por línea de cada archivo.

## Reparación prioritaria: importación Access

El importador podía avanzar con colecciones vacías si faltaban tablas esenciales tras extraer el archivo, creando el riesgo de reportar como completada una migración sin datos centrales. Ahora exige `ITEM`, `PEDIDOS` y `DETALLE_PEDIDO` antes de mapear y persistir; las tablas migrables opcionales que falten producen advertencias. Se añadieron pruebas con fixture sintético para fuente incompleta y para el mapeo/persistencia de un lote válido.

La extracción de un `.mdb` real no se validó: este entorno no tiene ACE/OLE DB funcional ni un MDB de prueba. Los fixtures comprueban la frontera de datos posterior a la extracción, no el proveedor ni la lectura del archivo. No se usaron bases productivas.

## Otros cambios

- `VerifyPassword` limita la contraseña a 256 caracteres y valida tamaños de salt/hash antes de PBKDF2; se añadieron aserciones de regresión.
- El workflow de Release fija Inno Setup 7.1.1 con SHA-256, valida ref y versión, y limita el dispatch manual a `main`.
- `Build-Release.ps1` regenera los recursos del instalador para la versión elegida y conserva paquetes anteriores.
- `.gitattributes` evita incluir contenido legado específico y checksums generados en los archivos fuente de Release; los archivos permanecen en el repositorio y en su historial.
- La documentación y metadatos de la rama se actualizaron a `1.3.3`.

## Resultados locales

| Comprobación | Resultado |
| --- | --- |
| Build Debug | Correcto, 0 advertencias, 0 errores |
| Build Release | Correcto, 0 advertencias, 0 errores |
| Tests Debug | 45/45 aprobados |
| Tests Release | 45/45 aprobados |

Estos resultados corresponden al código actual del worktree. El empaquetador produjo un Setup Inno Setup 7.1.1 de 50.892.006 bytes y un ZIP portable de 71.039.189 bytes (307 entradas). Se comprobó que el ZIP contiene la aplicación, dependencias administradas y `portable.flag`, no contiene MDB/ACCDB/UDL ni material `legacy`, y que su modo portable apunta a `Config`, `Data` y `Logs` locales. El ejecutable de distribución pasó un sondeo SQLite sintético (`JournalMode=wal; QuickCheck=ok`).

SHA-256: Setup `cc92c4aefd843dc3832124e8b8e61c6f8538057d59bd5487815a6296aafd5497`; ZIP `c0de40151f1e583c32f1fdb7798ef29d2beb4fe36bf7893cf28b6aa50e05a1dd`. La extracción contra MDB real sigue sin validarse. La ejecución del instalador no se probó. Este informe no confirma publicación de la Release.

## Límites de auditoría

- Se usó inventario, búsqueda estática y lectura directa de áreas relevantes; no hubo lectura manual línea por línea del inventario completo.
- No se hizo revisión visual manual exhaustiva de formularios en múltiples resoluciones/DPI ni perfilado de rendimiento.
- La compatibilidad con MDB depende de ACE/OLE DB instalado y registrado, todavía no comprobada en una importación real.
