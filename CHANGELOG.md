# Registro de Cambios (Changelog)

Todas las modificaciones relevantes de **Solicitud de Importaciones** se documentan en este archivo siguiendo [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y [Versionado Semántico](https://semver.org/lang/es/).

## [1.4.7] - 14-12-2026

### Agregado y Mejorado
- **Dashboard Ejecutivo Modernizado (`DashboardTab`, 8 KPIs):**
  - Nuevos indicadores según lógica de negocio (`DashboardResumen` y `GetDashboardResumenAsync`):
    1. **Solicitudes Este Mes (`PE` / `TE` y monto mensual CLP)**
    2. **Solicitudes Año en Curso (`PE` / `TE` y monto anual CLP)**
    3. **Histórico Activo (`PE` / `TE` y anuladas)**
    4. **Monto Activo Acumulado (CLP)**
    5. **Proveedor Principal** (mayor cantidad de solicitudes activas, monto CLP y tooltip con Top 3 proveedores)
    6. **Cantidad por Tipo de Trámite** (`Repuesto`, `Instalación Inmediata`, `Instalación Inmediata Urgente`)
    7. **Análisis de Proformas** (`Proformas distintas`, `Con archivo adjunto` y `Pedidos con proforma`)
    8. **Control Bodega, SAP y Maestro** (`Líneas pendientes`, `Recibidas`, `Pedidos sin N° SAP` e `Ítems maestro`)
  - Tarjetas interactivas clicables hacia su módulo correspondiente, acceso rápido **Análisis Proformas** y barra de acciones en una sola fila.
- **Reordenamiento de Módulos en Barra Lateral (`MainForm`):**
  - **Análisis Proformas (`Ctrl+4`)** ahora aparece justo debajo de **Informes y Moderación (`Ctrl+3`)** (`Cotizaciones` `Ctrl+5`, `Recepción Bodega` `Ctrl+6`, `Catálogos` `Ctrl+7`, `Migración Access` `Ctrl+8`, `Seguridad` `Ctrl+9`).
  - `INavigationBridge` ampliado con `NavigateToModule<T>()` para eliminar dependencias por índice en cruces entre módulos.

### Pruebas
- Nueva prueba de integración `DashboardResumenKpisModernizadosPorPlantaMesAnioProveedorYTramiteFuncionan` y actualización de auditoría UI (`60/60` aprobadas en `Debug` y `Release`).

## [1.4.6] - 14-12-2026

### Agregado y Reparado
- **Vista Previa Corporativa Instantánea (`CorporatePrintPreviewDialog`) y Selector de Impresora:**
  - Resuelve de raíz el congelamiento en todas las vistas previas cuando Windows tiene una impresora de red predeterminada desconectada o con error (`\\srvprintplac\...`): las páginas ahora se renderizan en memoria GDI+ a alta resolución mediante `CorporatePrintDocument` sin invocar al Print Spooler de red.
  - Incluye barra corporativa con paginación (`Anterior` / `Siguiente`), `Zoom` adaptable (`Ajustar Página`, `Ancho Completo`, `75%–150%`), combo **Impresora** priorizando **Microsoft Print to PDF**, botón **Imprimir** directo a la impresora elegida y botón **Elegir Impresora...** para abrir el cuadro de diálogo de Windows (`UseEXDialog = true`).
  - En `DirectPrintService`, todas las fábricas de impresión aplican una impresora local segura (`Microsoft Print to PDF`) antes de leer orientación/márgenes, y `PrintWithDialog` preselecciona `Microsoft Print to PDF` o la última impresora elegida en la sesión.

### Pruebas
- Auditoría UI y layout extendida a `CorporatePrintPreviewDialog` (`CorporatePrintPreviewDialogRenderizaEnMemoriaYPriorizaMicrosoftPrintToPdf` y `DialogosLayoutNoSolapanControlesHeterogeneosYUsanAutoScaleDpi`): **59/59** pruebas aprobadas en `Debug` y `Release`.

## [1.4.5] - 14-12-2026

### Reparado
- **Causa raíz en Análisis de Proformas, Editor PE/TE y Exportes con líneas de descuento históricas (`ArgumentException`):**
  - `ImportacionCalculator.CalcularTotales` rechazaba líneas históricas migradas desde `BDPañol.mdb` con cantidad o costo unitario negativo (`PE-336`, `PE-601`, `PE-953`), provocando fallos al consultar `Análisis Proformas` sin filtro o al abrir/exportar esas solicitudes. Ahora admite descuentos de línea válidos (`Cantidad < 0` XOR `CostoUnitario < 0`) rechazando únicamente el doble negativo (`Cantidad < 0` y `CostoUnitario < 0`).
  - `DetallePedidoDialog` actualizado para permitir editar y previsualizar líneas de descuento históricas sin bloqueo de validación; `PedidosTab.RecalculateTotals` agrega protección ante ediciones inválidas en celda.
  - `GetProformasAnalisisAsync` excluye marcadores heredados `'0'` sin archivo adjunto (preservando adjuntos sin N° como `PE-11159`) y protege el cálculo consolidado ante anomalías extremas.

### Optimizado
- **Esquema SQLite WAL v8:** Agrega índices dedicados `idx_det_pedido_proforma_nc` e `idx_pedido_proforma_id_nc` y optimiza agregación por grupo (< 90 ms sobre 1.321 proformas / 7.910 detalles).
- **`ProformasTab`:** Evita múltiples recargas simultáneas en `Limpiar` (`_suppressFilterEvents`), cancela consultas anteriores en vuelo (`CancellationTokenSource`) y ejecuta comprobaciones de archivos/carpetas UNC fuera del hilo UI (`Task.Run`).

### Pruebas
- Pruebas `CalcularTotalesAdmiteDescuentosDeLineaYRechazaDobleNegativo` y `ProformasYExportesConDescuentosDeLineaYPlaceholdersHistoricosFuncionan`, además de validación integral contra copia de la base real (1.316 pedidos, 1.321 proformas, `0` errores).

## [1.4.4] - 14-12-2026

### Agregado
- **Administración CRUD Completa de Usuarios (`SeguridadAuditoriaTab`):**
  - Búsqueda en vivo (`_txtBuscarUsuario`) y filtro por estado (`Todos`, `Activos`, `Inactivos`, `Bloqueados`).
  - Edición completa de cuentas incluyendo `NombreUsuario` (validando duplicados), `NombreCompleto`, `PerfilId`, activación/desactivación, cambio forzado de clave, contraseña PBKDF2-SHA256 con botón **Ver** y **Generar** (`RandomNumberGenerator`), **Desbloquear** intentos fallidos y **Eliminar** protegido (bloquea auto-eliminación y desactivación/retiro del último Administrador activo).
  - Menú contextual de clic derecho ampliado sobre grilla y panel de formulario.
- **Nuevo Módulo 9 — Análisis e Informe de Proformas (`ProformasTab`, `Ctrl+9`):**
  - Consulta maestra-detalle de proformas vinculadas a solicitudes PE/TE filtrable por Planta (`PE`/`TE`), Estado, rango de fechas, solo con archivo adjunto y búsqueda de texto.
  - KPIs en tiempo real, apertura directa de la Solicitud PE/TE en `Ctrl+2`, apertura de archivo/carpeta adjunta, vista previa e impresión directa GDI+ (`DirectPrintService`) y exportación corporativa a **Excel (`.xlsx`)** y **PDF** con precisión de **3 decimales**.
  - Menú contextual completo de clic derecho en grillas maestra y detalle.

### Pruebas
- Nueva prueba de integración `UsuariosCrudCompletoYAnalisisProformasConExportesFuncionan` y nueva prueba UI `SeguridadAdminCrudYModuloProformasUiFuncionanCorrectamente`.

## [1.4.3] - 14-12-2026

### Mejorado
- **Separación explícita entre `Previsualizar Solicitud Oficial` y `Previsualizar Ficha` en todo el sistema:**
  - `DirectPrintService.CreatePedidoPrintDocument` ahora renderiza el formato oficial completo de la Solicitud de Importación (tabla de cabecera de 5 filas con `DE / PARA / CC`, grilla de detalle con bordes y envoltura multilínea, tabla FX de 3 columnas a 3 decimales con resaltado CLP, firmas centradas y pie paginado).
  - En `PedidosTab`, los botones **`Prev. Solicitud`** y **`Prev. Ficha`** permiten previsualizar sin guardar ambos formatos de manera independiente; `EntityPreviewDialog` incorpora **`Previsualizar Ficha`**, **`Imprimir Ficha`** y **`Previsualizar Documento`** cuando aplica documento oficial.
  - Menús contextuales de clic derecho actualizados globalmente (`ContextMenuHelper`, `PedidosTab`, `PedidosGestionTab`, `DashboardTab`, `RecepcionesTab`, `CotizacionesTab`, `CatalogosTab`, `MigracionMdbTab`, `SeguridadAuditoriaTab` y diálogos) separando claramente **Visualizar Ficha**, **Previsualizar Ficha**, **Imprimir Ficha**, **Previsualizar Documento Oficial** y **Previsualizar Tabla / Grilla**.

## [1.4.2] - 14-12-2026

### Agregado
- **Botón `Previsualizar` (sin guardar) en Solicitudes PE / TE (`PedidosTab`):** permite abrir la vista previa oficial GDI+ del borrador o cambios en pantalla (`BuildDraftPedidoFromUi`) **antes** de guardar en SQLite o exportar a Excel/PDF.

## [1.4.1] - 14-12-2026

### Optimizado y Reparado
- **Lector Dual Access x64/x32 Zero-Dependencias (`MdbMigrationService`):**
  - Mantiene ambos lectores integrados: **OLE DB 64-bit nativo** (`ACE 16/12`, `Jet 4.0`) y **lector 32-bit SysWOW64** (`Jet 4.0` incluido en Windows), informando de forma limpia el motor activo sin falsos avisos de excepción cuando el lector de 32 bits opera con éxito.
  - Reescritura del extractor 32-bit con escritor JSON **streaming** (`StreamWriter` + `Columns/Rows`) libre de reflexión `PSObject` y sobrecarga de `ConvertTo-Json`, acelerando la extracción de `BDPañol.mdb` (14 tablas, ~8.984 ítems, 1.316 pedidos, 7.910 detalles, 9.360 anomalías reparadas en ~28 s sobre red UNC).
  - Redondeo uniforme a **3 decimales** en importes migrados (`Subtotal`, `ValorCostoA1..4`, `Total`, `TotalPesos`, `CostoUnitario`) para total coherencia con `v1.4.x`.

## [1.4.0] - 14-12-2026

### Agregado
- **CRUD completo y reordenamiento en Solicitudes PE/TE (`PedidosTab`):** edición directa en grilla y mediante el diálogo `DetallePedidoDialog` (N°, Cód. SAP, Cód. Proveedor, Destino, Proforma, Denominación, Cantidad, Valor y Moneda), botones e ítems de menú contextual **Subir**, **Bajar** y **Duplicar Línea**.
- **Edición de remitentes y destinatarios (`RemitentesDestinatariosDialog`):** gestión por solicitud de **DE (Firmantes)**, **PARA** y **CC** desde barra de herramientas y menú contextual, con restauración desde planta y persistencia en **esquema SQLite v6** (`de_remitentes`, `para_destinatario`, `cc_destinatario`).
- **Sincronización automática con catálogo `ITEM`:** al guardar solicitudes PE/TE o cotizaciones, los cambios en `CodSap`, `CodProveedor` y `Descripcion` se sincronizan automáticamente en el maestro `item`.

### Mejorado
- **Precisión de 3 decimales (`0,000` / `#,##0.000`):** cálculos en `ImportacionCalculator` y visualización en grillas, tarjetas de resumen, KPIs, Excel (`$ #,##0.000`), PDF e Impresión Directa GDI+, incluyendo `TOTAL EN PESOS (CLP)`.
- **Formato oficial impreso en Excel, PDF e Impresión Directa:** replica la hoja física de planta (`N°`, `DE:` multilínea con cargos, `ENVIADO:`, `PARA:`, `CC:` separados, `ASUNTO: Solicitud de importación repuestos ...`, `TRÁMITE: Para ...` y desglose FX) eliminando referencias heredadas a `Consulta SAP #`.
- **Edición completa en Cotizaciones (`CotizacionesTab`):** edición inline de posición, códigos, denominación, cantidad (`0.###`) y anexo, junto con Subir/Bajar/Duplicar línea en menú contextual.

### Pruebas
- Nuevas pruebas unitarias, de integración (TE-111445, sincronización `ITEM`, `DE/PARA/CC`, XLSX/PDF a 3 decimales) y UI (`DetallePedidoDialog`, `RemitentesDestinatariosDialog` y editabilidad inline de `PedidosTab`).
- Suite completa: **55/55** pruebas aprobadas en `Debug` (18 s) y **55/55** en `Release` (19 s), con **0 advertencias y 0 errores**.

## [1.3.7] - 13-12-2026

### Actualizado
- Dependencias NuGet a su última versión estable: `Microsoft.Data.Sqlite` 11.0.1, `System.Data.OleDb` 11.0.1, `iTextSharp.LGPLv2.Core` 3.8.9, `Microsoft.NET.Test.Sdk` 18.13.0, `xunit.runner.visualstudio` 4.0.2 y `coverlet.collector` 10.1.1 (`ClosedXML` 0.105.1 y `xunit` 2.9.3 ya estaban al máximo).
- Solución completa compilada con 0 errores y 0 advertencias bajo `TreatWarningsAsErrors` + analizadores `latest-recommended`.

### Eliminado
- `RemitentesDestinatariosDialog`: código muerto nunca invocado; la configuración de destinatarios se edita en Catálogos y los campos del pedido se conservan.

## [1.3.6] - 11-12-2026

### Mejorado
- La grilla de Solicitudes PE/TE permite abrir la edición completa de cualquier línea con doble clic o desde **Editar Línea Completa...** en el menú contextual.
- Se pueden modificar posición, códigos SAP/proveedor, denominación, destino, proforma, cantidad, valor y moneda; cambiar la posición reordena las líneas y actualiza sus totales.
- **Actualizar Lista** pide confirmar antes de descartar cambios pendientes.

### Pruebas
- Prueba de interfaz para edición desde el menú contextual, reordenamiento, persistencia SQLite y apertura del editor con doble clic.
- Suite completa: 52/52 pruebas aprobadas en Debug y 52/52 en Release.

## [1.3.5] - 11-12-2026

### Reparado
- El importador ACE/Jet construye una cadena OLE DB compatible con `Data Source`, elimina `Connect Timeout` incompatible y conserva `Mode=Read` para abrir MDB sin escritura.
- La historia registra `COMPLETADA` solo después de validar los conteos, ejecutar `quick_check` y confirmar cero violaciones de claves foráneas en la transacción SQLite.
- El resumen explica las filas omitidas de snapshots de consulta, filas migrables no mapeables y relaciones padre inválidas, sin confundirlas con una importación completa de esos registros.

### Pruebas
- Se añadieron regresiones sintéticas para la cadena OLE DB y el conteo/aviso de tablas snapshot excluidas.
- Se verificó una importación MDB real del usuario en una SQLite temporal aislada; no se guardaron ni publicaron el archivo, sus filas ni métricas de negocio.
- Suite completa: 51/51 pruebas aprobadas en Debug y 51/51 en Release.

## [1.3.4] - 11-12-2026

### Reparado
- El importador MDB ahora diagnostica cada proveedor OLE DB x64/x86 y señala que ACE/Jet debe instalarse por separado; los fallos de extracción y validación se registran como `FALLIDA`, sin marcar un lote incompleto como completado.
- Los contadores del historial reflejan todas las tablas leídas y las filas aplicables/omitidas; la importación mantiene el lote en una transacción SQLite atómica y registra fallos después del rollback.
- Los errores se escriben por fecha, módulo y operación bajo `Logs\Errors`; el instalador concede escritura solo a esa carpeta y el logger redacciona credenciales conocidas y usa `%LocalAppData%` como fallback.
- Las acciones principales de interfaz muestran la ruta exacta del registro de error y el workflow de Release rechaza tags cuyo commit no esté incluido en `main`.

## [1.3.3] - 11-12-2026

### Seguridad y publicación
- `PasswordSecurity.VerifyPassword` ahora rechaza hashes/salts almacenados con longitudes inválidas y contraseñas de inicio mayores al límite admitido, sin lanzar excepciones durante el login; se añadieron regresiones.
- La importación Access exige las tablas esenciales `ITEM`, `PEDIDOS` y `DETALLE_PEDIDO` y advierte si faltan otras tablas migrables, evitando registrar importaciones vacías o parciales como exitosas.
- Se añadieron pruebas sintéticas para fuente incompleta y mapeo/persistencia; la extracción con ACE/OLE DB real no se validó en este entorno.
- El workflow fija Inno Setup 7.1.1 y valida su SHA-256 antes de instalarlo; además bloquea publicación manual fuera de `main` y exige que el tag coincida con `VERSION.txt`.
- El empaquetado regenera los recursos del instalador para la versión publicada y conserva paquetes locales de versiones anteriores.
- Los archivos `legacy/` y el checksum generado se excluyen de los archivos fuente de Release para no distribuir configuraciones de red ni hojas de cálculo históricas.

## [1.3.2] - 11-12-2026

### Agregado
- **Alta inicial segura:** asistente `FirstAdminSetupDialog` para crear el primer administrador en bases nuevas, sin usuarios ni claves sembradas.
- **DE / PARA / CC por solicitud:** remitentes y destinatarios editables con `RemitentesDestinatariosDialog`, restauración desde la configuración de planta y persistencia en el pedido (esquema v6).
- **Edición completa de líneas:** `DetallePedidoDialog` para modificar posición, códigos, denominación, destino, proforma, cantidad, valor y moneda; en cotizaciones se pueden editar columnas, reordenar y duplicar filas.
- **Precisión de 3 decimales** en cálculos, exportaciones XLSX/PDF, impresión y grillas.
- **Sincronización de catálogo** desde solicitudes y cotizaciones, condicionada al permiso `EditarMaestroItems`.

### Seguridad
- Eliminada la cuenta administradora con contraseña fija de la inicialización de bases nuevas; el primer administrador se crea desde un asistente con validación de complejidad, transacción serializable y registro de auditoría.
- Añadida migración SQLite v7 no destructiva que exige rotar la clave heredada de `barriagada` en instalaciones existentes.
- Los comandos CLI de auditoría, importación y captura requieren credenciales inyectadas por variables de entorno.

### Corregido
- Actualizada la prueba de formato de cantidades a la precisión de hasta tres decimales que ya entrega el exportador.
- El campo de usuario de inicio ya no propone una cuenta fija en instalaciones nuevas.
- La sincronización del catálogo maestro desde solicitudes y cotizaciones ahora solo se ejecuta si la sesión tiene `EditarMaestroItems`; antes cualquier usuario que guardara una solicitud podía sobrescribir Cod. SAP, Cod. Proveedor y Denominación del ítem.
- `PasswordSecurity.HashPassword` aplica la misma política de complejidad que el alta de usuarios y rechaza contraseñas de más de 256 caracteres.
- Las nuevas sobrecargas de guardado mantienen `CancellationToken` como último parámetro (CA1068), sin suprimir analizadores.

## [1.3.1] - 11-12-2026

### Reparado
- **Instalador Inno Setup 7 (`SolicitudImportaciones.iss`):**
  - Configurado `DefaultDirName=C:\Temp\SolicitudImportaciones`, `DisableDirPage=no`, `UsePreviousAppDir=no` y `AlwaysShowDirOnReadyPage=yes` para que el asistente pregunte siempre la carpeta de destino (incluso en reinstalaciones o actualizaciones) proponiendo `C:\Temp\SolicitudImportaciones\` como ruta predeterminada.
  - Actualización de versión, banners `AssetBuilder`, `InfoSoftware.rtf` y capturas a **v1.3.1**.

## [1.3.0] - 11-12-2026

### Eliminado y Limpiado
- **Eliminación Completa del Módulo Consulta SAP y Conector SAP PRD:**
  - Eliminados `ConsultaSapTab.cs`, `SapConexionDialog.cs`, `SapStockExcelReader.cs`, `SapGuiConnectorService.cs` y la dependencia `ExcelDataReader`, junto con `SapConnectionSettings`, `ConsultaStockSap`, `ItemConsultaStock`, `ISapImportService`, `ISapConnectorService` y métodos/capturas heredadas asociadas.
  - Consolidado el flujo principal en **8 módulos (`Ctrl+1` .. `Ctrl+8`)**, reemplazando el acceso y KPI de stock SAP en `DashboardTab` por el indicador directo de **Cotizaciones** y puente genérico `ItemTransferenciaPedido`.
  - Sustitución de `PermisoSistema.ConsultarStockSap` por `PermisoSistema.ConsultarInformacion` y retiro de `PermisoSistema.ImportarConsultaSap` (`4`), preservando el catálogo de `12` permisos vigentes.

### Reparado y Mejorado
- **Informes y Moderación (`PedidosGestionTab`):**
  - El filtro por rango de fechas ahora inicia **activado (`Checked = true`)** por defecto y al presionar **Limpiar**, fijando automáticamente fecha de inicio al **1° día del mes en curso** (`new DateTime(hoy.Year, hoy.Month, 1)`) y fecha de término al **día actual (`DateTime.Today`)**.
  - Validación fluida al ajustar manualmente fechas (aviso no intrusivo en barra de estado) y ensanchamiento de columnas de cabecera (`Planta`, `Líneas`, `Creado Por`, `Fecha`) más selectores de fecha (`100 px`) para eliminar recortes visuales.
- **Migración Automática SQLite WAL `v3` (Esquema Interno `v5`):**
  - Limpieza automática no destructiva en `role_profiles`: retira el permiso obsoleto `4` (`ImportarConsultaSap`) manteniendo intactos los roles personalizados y actualizando las descripciones base del sistema.
- **Versionado, Gráficos y Pruebas (`41/41`):**
  - Gráficos Inno Setup (`AssetBuilder` sin textos SAP) y `InfoSoftware.rtf` simplificados a **v1.3.0 / SQLite WAL v3**, **13 formularios** validados con `AutoScaleMode.Dpi`, suite **xUnit 41/41** verificada en `Debug` (`26 s`) y `Release` (`25 s`–`26 s`) con **0 errores y 0 advertencias**.

## [1.2.2] - 07-12-2026

### Reparado, Asegurado y Optimizado (Auditoría Integral)
- **Integridad de Datos y Esquema SQLite WAL `v4`:**
  - Sustitución de `INSERT OR REPLACE` en `ApplyMdbBatchAsync` por `INSERT ... ON CONFLICT DO UPDATE SET ...`, eliminando borrados implícitos por `ON DELETE CASCADE` en reimportaciones MDB.
  - Migración automática a esquema **v4**: clave primaria compuesta `(id_cotizacion, posicion)` en `detalle_cotizacion`, carga/persistencia completa de `pedido_proforma` (`ProformasAdicionales`), índices `COLLATE NOCASE` con predicados indexables y `SqliteCacheMode.Private`.
  - Asignación FIFO exacta por posición en `RecalculateDetalleRecepcionEstadosTxAsync` cuando un ítem aparece en múltiples líneas de una orden, corrigiendo también la agregación SQL en `GetPedidosPendientesPorItemAsync`, `GetTodosPendientesParaInformeAsync` y `GetItemsConsultaStockAsync` (`HAVING MAX(...)`).
  - Cálculo atómico del correlativo al crear órdenes concurrentes, bloqueo atómico tras intentos fallidos en `VerifyLoginAsync` y protección de perfiles del sistema y último administrador (`SeguridadAdmin`).
- **Dominio, Importación SAP, Migración MDB y Seguridad:**
  - Clampeo en cero con preservación de descuentos negativos en `ImportacionCalculator`; control anti-colisión al cruzar `1.000.000` en `BuildNextOrderId`; limpieza completa de fechas cero Access (`1899-12-30` / `30/12/1899`) y acotamiento `2013-2019` en `NormalizeLegacyOrderRates`.
  - Parser CSV **RFC-4180** completo con autodetección de delimitador (`;`, `,`, `\t`), fallback `Windows-1252`, `FileShare.ReadWrite` y lectura de metadatos adyacentes sin `:` en `SapStockExcelReader`.
  - Lectura asíncrona en paralelo de `StandardOutput`/`StandardError` (PowerShell 32 bits) en `MdbMigrationService`; uso de `ArgumentList` saneado en `SapGuiConnectorService`; limpieza de buffers en memoria y rotación automática a 14 días en `AppLogger`.
- **Interfaz WinForms `PerMonitorV2`, Impresión GDI+ y Experiencia de Usuario:**
  - Arranque asíncrono sin `Application.DoEvents + Thread.Sleep` en `SplashForm`, lazo de recuperación interactiva en fallos de arranque DB y recarga en caliente segura (`ReloadRuntimeRequested`).
  - Sonda UNC no bloqueante (`ResolveSafeInitialDirectoryAsync` 1200 ms), exportación en hilo secundario (`RunExportDialogAsync`), bloqueo seguro `_busyDepth` y `AutoScaleMode.Dpi` en los `14` formularios.
  - Refuerzo RBAC en diálogos, menú contextual y `NavigationBridge`; diálogo nativo de selección de grupo en `ConsultaSapTab` (sin `Microsoft.VisualBasic.InputBox`); reinicio de cursores en `doc.BeginPrint` para las 5 factorías de `DirectPrintService`; supresión de cabeceras huérfanas y caché GDI+ en `AppTheme`.
- **Limpieza de Código Muerto y Suite de Pruebas (`41/41`):**
  - Eliminación de `DoubleBufferedPanel`, dependencia no usada `Microsoft.Extensions.DependencyInjection` y recurso embebido duplicado en Desktop; **+19 nuevas ejecuciones automatizadas** (`41/41` en `Debug` y `Release`, `0` advertencias / `0` errores). Véase detalle completo en [docs/AUDITORIA_INTEGRAL.md](docs/AUDITORIA_INTEGRAL.md).

## [1.2.1] - 01-12-2026

### Reparado y Mejorado
- **Rediseño Visual y Corrección Estructural Completa de Exportaciones Excel (`.xlsx`), PDF e Impresión Directa GDI+:**
  - **Encabezado Corporativo Unificado de Alto Contraste (`#0B253A`):** Banda superior azul marino oscuro sin colisiones ni líneas divisorias intermedias, alojando el wordmark dorado **Cambiaso** con proporción original (`512x269`, sin deformación) y subtítulo cyan claro en los 6 exportadores Excel (`Solicitud PE/TE`, `Cotización`, `Pendientes`, `Recepción`, `Auditoría`, `Informe Consolidado`), 4 exportadores PDF y `DirectPrintService`.
  - **Eliminación de Columnas Partidas / Recortadas en Excel (`FitToPages(1, 0)` + Alturas Dinámicas):** Configuración explícita de orientación (`Portrait` en Solicitud/Cotización; `Landscape` en Pendientes/Recepción/Auditoría/Informe), ajuste automático a 1 página de ancho, repetición automática de encabezados de tabla en páginas 2+ (`SetRowsToRepeatAtTop` en Excel y `HeaderRows = 1` en PDF) y cálculo determinístico de alturas de fila (`CalculateWrappedRowHeight` + `WrapText`) para evitar recortes en descripciones, destinos, proveedores, trámites, firmas y fechas UTC ISO-8601.
  - **Descuentos Negativos y Tasas FX Completas:** Corrección crítica en `PdfExportService` y `DirectPrintService` (`ValorCostoA1..A4 != 0` en lugar de `> 0`) para mostrar descuentos negativos (p. ej. `-10% DESCUENTO`) en rojo legible; inclusión completa de `TasaDkkLibraUsd`, `TasaUsdEuro` y `TasaClp` en PDF/Print; fusión amplia `Cols 6..8` en Excel para que ninguna etiqueta de conversión se corte.
  - **Formato Numérico Limpio (`es-CL`) y Pie de Página Paginado:** Eliminación de la coma decimal huérfana en cantidades enteras (`#,##0` vs `#,##0.##`), limpieza de guiones vacíos en Contacto de Cotización, separación limpia de líneas de firma en PDF mediante columna espaciadora central sin bordes, y pie de página corporativo con fecha/hora de generación y numeración (`Pág. N`) en Excel y PDF (`CorporatePdfPageEvents`).
- **Pruebas Automatizadas (`22/22`):** Nuevo caso de integración (`ExportadoresIncluyenDescuentosNegativosTasasFxYAjusteDePaginaSinRecortesAsync`) verificando contenido PDF, formatos numéricos, tasas FX, descuentos negativos y `PagesWide = 1` en todas las hojas Excel.

## [1.2.0] - 01-12-2026

### Agregado
- **Menús Contextuales Completos (Clic Derecho) en Todos los Formularios y Grillas (`ContextMenuHelper`):**
  - Integración unificada en las **14 grillas de módulos y catálogos/diálogos** más **todos los formularios y paneles sin grilla** (`DashboardTab`, `PedidosTab`, `PedidosGestionTab`, `ConsultaSapTab`, `CotizacionesTab`, `RecepcionesTab`, `CatalogosTab`, `MigracionMdbTab`, `SeguridadAuditoriaTab`, `LoginDialog`, `SapConexionDialog`, `ConfiguracionDbDialog`, `ChangePasswordDialog`, `AboutDialog`, `ItemEditorDialog`, `ItemPickerDialog`, `ItemCostosDialog`, `ItemDestinosDialog`, `ItemPendientesDialog`, `RecepcionIngresoDialog`).
  - Selección automática de fila bajo el puntero al hacer clic derecho y habilitación dinámica según permisos RBAC y selección activa.
  - Opciones consistentes en todo el sistema: **Visualizar Ficha / Detalle...**, **Previsualizar Impresión...**, **Imprimir Directo...**, acciones **CRUD completas** específicas de cada entidad, **Copiar Valor / Fila** y **Actualizar**.
- **Visualizador Corporativo de Fichas (`EntityPreviewDialog`):**
  - Modal corporativo de solo lectura para inspeccionar todos los atributos de cualquier fila o formulario con **Previsualizar Impresión**, **Imprimir Directo** y **Copiar Resumen** en un clic.
- **Motor Universal de Vista Previa e Impresión Directa (`DirectPrintService` Extendido):**
  - Soporte nativo GDI+ extendido para **Cotizaciones (`CreateCotizacionPrintDocument`)**, cualquier **Grilla (`CreateGridPrintDocument`)** con paginación automática y ajuste proporcional de columnas, **Fichas de Formulario (`CreateFichaPrintDocument`)** y envío a impresora mediante `PrintDialog` (`PrintWithDialog`) con botón **Imprimir** agregado también en Cotizaciones.
- **Auditoría UI Ampliada (`DesktopUiAuditTests`):** Verifica automáticamente presencia de menú contextual (`Visualizar`, `Previsualizar`, `Imprimir`, iconos) en cada grilla y formulario más renderizado GDI+ multi-formato.

## [1.1.0] - 01-12-2026

### Agregado
- **Prioridad Operativa PE / TE y Nuevo Panel `Informes y Moderación` (`Ctrl+3`):**
  - Reordenación del flujo de trabajo en `MainForm` ubicando **Solicitudes PE / TE** (`Ctrl+2`) y **Informes y Moderación** (`Ctrl+3`) inmediatamente después del **Dashboard Ejecutivo** (`Ctrl+1`).
  - Nuevo módulo `PedidosGestionTab` con filtros multicriterio (`Planta`, `Estado`, `Trámite`, `Rango de Fechas`, búsqueda en vivo sobre N° Pedido, Proveedor o SAP PO), indicadores en línea, moderación auditada de estados (`Activo`, `Pendiente`, `Completado`, `Anulado` con registro `MODERAR_ESTADO`), edición directa (`OpenOrderInEditor`), duplicación hacia `PE` o `TE` (`DuplicatePedidoAsync`), eliminación controlada e informes consolidados nativos en **Excel (`.xlsx`)** y **PDF**.
- **Conector SAP PRD (`192.168.3.87:3201` / `ZMM_PAP`) con DPAPI Local (`SapGuiConnectorService` + `SapConexionDialog`):**
  - Preconfiguración no secreta para `Produccion_PE` (`192.168.3.87`, Instancia `01`, ID `PRD`, Mandante `300`, Usuario `barriagada`).
  - Diagnóstico de conectividad TCP (`TestConnectionAsync`), detección/lanzamiento de `sapshcut.exe` y cifrado local por usuario Windows mediante **Windows DPAPI (`crypt32.dll`)** sin almacenar credenciales en texto plano ni en el repositorio.
- **Impresión Directa Nativa GDI+ (`DirectPrintService`):**
  - Vista previa e impresión directa con identidad corporativa para solicitudes individuales **PE / TE** y para **Informes Consolidados** directamente desde WinForms (`PrintDocument` + `PrintPreviewDialog`).

### Mejorado / Optimizado
- **Rendimiento SQLite WAL v3:** Cache ampliada (`PRAGMA cache_size = -32000`, `temp_store = MEMORY`), índices `COLLATE NOCASE` y compuestos (`idx_pedidos_estado_planta_fecha`, `idx_pedidos_fecha_id`, `idx_det_pedido_pos`, `idx_rec_pedido_item`, `idx_gi_item_grupo`), eliminación de `UPPER(...)` que invalidaba índices en joins SAP y consulta acotada `LIMIT 12` en Dashboard Ejecutivo.
- **Rendimiento de Grillas, Exportación y Formularios WinForms:** Carga por lotes `AppTheme.PopulateGridFast` (`Rows.AddRange`), búsqueda en vivo con debounce (`220 ms`) en Gestión PE/TE, Consulta SAP P020, Catálogos y Selector de Ítems, carga diferida por sub-pestaña en Catálogos, caché en memoria de wordmark y fuentes PDF, y ajuste acotado de columnas ClosedXML.
- **Pruebas Automatizadas Ampliadas (`21/21`):** Nuevas pruebas de integración SAP DPAPI, CRUD/Moderación PE/TE, impresión directa GDI+ y benchmark de rendimiento con 1.500 ítems + 120 pedidos + exportación Excel/PDF (< 1 s).

## [1.0.0] - 01-12-2026

### Agregado
- **Migración integral de plataforma a .NET 11 (`net11.0-windows` x64 Self-Contained):** reemplazo completo de libro Excel VBA `Generacion de pedidos Repuestos P020.xls` y librerías dependientes de Microsoft Office/Access.
- **Motor SQLite WAL v3 (`Microsoft.Data.Sqlite 11.0.0`):** persistencia local/red con `PRAGMA journal_mode=WAL`, respaldo en línea y esquema unificado de 17 tablas + migración de las 14 tablas originales de `BDPañol.mdb`.
- **Módulo de Auditoría y Migración Access (`MdbMigrationService`):** auditoría no destructiva de `BDPañol.mdb` con respaldo automático OLE DB 32 bits (`SysWOW64`), saneamiento de `DETALLE_PEDIDO` huérfanos, corrección de `COSTOS_ITEM` `"cod sap"`, reparación histórica de tasas CLP 2013-2019 (`Total_pesos=1`), limpieza de `"0:00:00"` en N° Pedido SAP y cálculo seguro de correlativos evitando outliers.
- **Lector zero-dependencias SAP P020 (`SapStockExcelReader`):** soporta planillas `.xls` (BIFF8), `.xlsx` y `.csv` manteniendo compatibilidad tanto con formatos históricos `P020.xls` como exportaciones ALV modernas.
- **Exportadores nativos Excel (`.xlsx`) y PDF (`.pdf`):** plantillas corporativas **Cambiaso Hnos. S.A.C.** para Planta PE, Planta TE, Solicitudes de Cotización, Stock Pendiente, Recepción en Bodega y Bitácora de Auditoría sin Excel ni impresoras PDF instaladas.
- **Seguridad RBAC y Auditoría Inmutable:** hashing PBKDF2-HMAC-SHA256 (100.000 iteraciones), bloqueo temporal tras 5 intentos fallidos, 4 perfiles preconfigurados con 13 permisos granulares y bitácora consultable/exportable.
- **Empaquetado Dual:** Instalador Windows x64 zero-dependencias (**Inno Setup 7**) + Paquete Portable (`portable.flag`) con suma de verificación SHA-256.
- **Suite de Pruebas Automatizadas (18 pruebas):** Unitarias, Integración SQLite/SAP/Excel/PDF, Funcionales End-to-End, Estrés de concurrencia WAL y Auditoría UI WinForms + RBAC.
