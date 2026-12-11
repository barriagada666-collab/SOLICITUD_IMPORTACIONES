# Revisión de seguridad y calidad

**Fecha:** 11-12-2026  
**Base:** `main` / `52b79d5` (`v1.3.1`) más cambios locales preexistentes del árbol de trabajo.  
**Entorno validado:** Windows x64, .NET SDK `11.0.100`, NuGet.org.

## Resumen

Se implementó alta inicial segura, se añadió una migración no destructiva que exige rotar la clave heredada y se corrigieron dos permisos/validaciones adicionales detectados durante la revisión. La solución compila en Debug y Release con **0 errores y 0 advertencias**; las suites pasan **43/43 en Debug y 43/43 en Release**. El análisis NuGet no encontró paquetes vulnerables. No se ha publicado una versión nueva.

## Hallazgos y acciones

| Prioridad | Hallazgo | Acción / estado |
| --- | --- | --- |
| Crítica | La base nueva sembraba una cuenta administradora con contraseña fija conocida y sin cambio obligatorio. | **Reparado.** Se eliminó el sembrado. `FirstAdminSetupDialog` crea el primer administrador elegido por la organización. `CreateInitialAdminAsync` valida complejidad, exige base sin usuarios, usa transacción serializable, PBKDF2 y auditoría. |
| Alta | Instalaciones existentes podían conservar la clave inicial publicada. | **Mitigado.** La migración v7 marca `DebeCambiarClave` en la cuenta heredada `barriagada`; el login fuerza el cambio. No borra usuarios, hashes ni datos. Se recomienda respaldar la BD antes de actualizar. |
| Alta | Los comandos CLI `--audit-mdb`, `--import-mdb` y `--capture-screenshots` autenticaban con credenciales incrustadas. | **Reparado.** Requieren `SOLICITUD_IMPORTACIONES_ADMIN_USER` y `SOLICITUD_IMPORTACIONES_ADMIN_PASSWORD`; si faltan o fallan, devuelven código `3`. |
| Alta | Guardar una solicitud o cotización sincronizaba el catálogo maestro sin verificar `EditarMaestroItems`, permitiendo a un usuario sin ese permiso sobrescribir Cod. SAP, Cod. Proveedor y Denominación del ítem. | **Reparado.** La sincronización es opt-in desde `ImportacionesAppService` solo cuando la sesión posee `EditarMaestroItems`. Prueba de regresión añadida. |
| Media | `HashPassword` aceptaba claves fuera de la política aplicada en el resto de altas y no limitaba su longitud. | **Reparado.** Aplica `ValidateComplexity`, incluido el máximo de 256 caracteres. |
| Media | La expectativa de un test de exportación pedía 2 decimales frente a los 3 del código auditado. | **Corregido el test** a `#,##0.###`, coherente con la precisión del exportador. |
| Media | El entorno no tenía fuentes NuGet configuradas (`NU1100`). | **Resuelto para la ejecución** con `--source https://api.nuget.org/v3/index.json`; no se modificó la configuración global del usuario. |

## Componentes revisados

- Cinco proyectos .NET: `Domain`, `Application`, `Infrastructure`, `Desktop` y `Tests`; WinForms `net11.0-windows`, SQLite WAL y exportación XLSX/PDF.
- Manifiestos, `Directory.Build.props`, `global.json`, workflows CI/release, README, CHANGELOG, instalador y documentación.
- Revisados también los cambios locales preexistentes (DE/PARA/CC, precisión a 3 decimales, nuevos diálogos y sincronización de catálogo). Se conservaron y se validaron; no se eliminó funcionalidad.
- 60 archivos `.cs` fuente revisados a nivel de duplicados por hash: sin duplicados exactos.

## Validación final observada

| Comprobación | Resultado |
| --- | --- |
| Build Debug | 0 advertencias, 0 errores |
| Build Release | 0 advertencias, 0 errores |
| Tests Debug | 43/43 aprobados |
| Tests Release | 43/43 aprobados |
| Paquetes vulnerables (`dotnet list package --vulnerable --include-transitive`) | Ninguno reportado en los 5 proyectos |
| Checksums de artefactos v1.3.1 existentes | SHA-256 verificados: ambos coinciden |
| `gh` / publicación | `gh` no instalado; sin credencial segura vigente. No se creó ni publicó release. |

## Credenciales

La contraseña heredada ya no se crea en bases nuevas ni aparece en los archivos actuales. Los commits y releases históricos de GitHub no se reescriben (no se usa `push --force`): cualquier clave inicial antigua debe considerarse comprometida y rotarse. El token de GitHub compartido en la conversación también debe revocarse y reemplazarse; no se guardó en el repositorio.

## Limitaciones

- No se hizo validación visual manual en múltiples resoluciones/DPI ni perfilado de RAM/CPU.
- No se probó la migración v7 sobre una copia de una base de producción real.
- Los artefactos de distribución actuales siguen siendo los de `v1.3.1`; no se generó un instalador/ZIP nuevo ni una release.
- La publicación en GitHub queda pendiente de una credencial nueva entregada de forma segura (`GH_TOKEN` en el entorno).
