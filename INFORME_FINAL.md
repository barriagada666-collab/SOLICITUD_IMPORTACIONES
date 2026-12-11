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

Estos resultados corresponden al código actual. El empaquetador local produjo y verificó los paquetes; además, el workflow de GitHub publicó la Release `v1.3.3` correctamente. El Setup publicado mide 50.884.564 bytes y el ZIP portable 71.039.110 bytes (307 entradas). SHA-256 de los assets publicados: Setup `99bf1001fd46fae4f9e6400b04ae42a4b3c402677d94d96c1a0551f8a1bcf633`; ZIP `9acb0a2a7b4a4b6beabb40d30ac837fd30f5d2bbe73839adf15c20fd33f26ab9`. Se descargó el manifiesto de checksums y sus valores coinciden con los digests que informa GitHub.

El ZIP contiene la aplicación, dependencias administradas y `portable.flag`, no contiene MDB/ACCDB/UDL ni material `legacy`, y su modo portable apunta a `Config`, `Data` y `Logs` locales. El ejecutable portable pasó un sondeo SQLite sintético (`JournalMode=wal; QuickCheck=ok`). La extracción desde un MDB real sigue sin validarse y el instalador no se ejecutó en modo instalación.

Release: https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.3.3<br>
Workflow exitoso: https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/actions/runs/48818520873<br>
Tag `v1.3.3`: commit `ec8d2cd1cad39305d50324b82a65a74a90f19745`.

GitHub Actions emitió una anotación no bloqueante sobre la deprecación de Node.js 20 en `actions/checkout@v4` y `actions/setup-dotnet@v4`; el workflow completó todos sus pasos correctamente.

## Límites de auditoría

- Se usó inventario, búsqueda estática y lectura directa de áreas relevantes; no hubo lectura manual línea por línea del inventario completo.
- No se hizo revisión visual manual exhaustiva de formularios en múltiples resoluciones/DPI ni perfilado de rendimiento.
- La compatibilidad con MDB depende de ACE/OLE DB instalado y registrado, todavía no comprobada en una importación real.
