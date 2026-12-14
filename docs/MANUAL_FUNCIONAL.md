# Manual Funcional de Usuario — Solicitud de Importaciones v1.4.7

## 1. Inicio de Sesión y Menús Contextuales

| Inicio de Sesión | Visualizador Corporativo (`Clic Derecho`) |
| :---: | :---: |
| ![Inicio de Sesión](screenshots/login.png) | ![Visualizador](screenshots/entity_preview.png) |

1. Al iniciar el sistema tras el arranque **Splash**, ingrese usuario y contraseña.
   - En una base nueva, complete el asistente de alta inicial y cree el usuario administrador con una clave elegida por la organización. En una base existente actualizada, cambie la clave de la cuenta heredada cuando el sistema lo solicite; no reutilice claves iniciales distribuidas anteriormente. Consulte [la revisión de seguridad](AUDITORIA_REVISION.md).
2. Si necesita apuntar a una base SQLite WAL v3 distinta o validar conectividad/respaldo en caliente, pulse **Base de Datos** antes de ingresar o **Base SQLite** desde la barra superior como Administrador.
3. **Clic Derecho en Todo el Sistema:** En cualquier grilla o formulario (incluidos diálogos de costos, destinos, ingresos, catálogos, migración y seguridad) puede hacer **clic derecho** para acceder al instante a **Visualizar Ficha / Detalle...** (`EntityPreviewDialog`), **Previsualizar Impresión...**, **Imprimir Directo...**, operaciones **CRUD completas** según perfil RBAC y copia rápida al portapapeles.

---

## 2. Módulos del Sistema (Orden Prioritario PE / TE)

### 2.1 Dashboard Ejecutivo (`Ctrl+1`)
![Dashboard Ejecutivo](screenshots/dashboard.png)

Presenta en tiempo real **8 tarjetas KPI corporativas**: **Solicitudes Este Mes (`PE`/`TE`)**, **Solicitudes Año en Curso (`PE`/`TE`)**, **Histórico Activo (`PE`/`TE`)**, **Monto Activo Acumulado (CLP)**, **Proveedor Principal (con Top 3)**, **Cantidad por Tipo de Trámite (`Repuesto` / `Inst. Inmediata` / `Urgente`)**, **Análisis Proformas** y **Bodega / SAP / Maestro (`Sin N° SAP` / `Líneas Pendientes`)**, junto con accesos directos hacia **Nueva PE/TE**, **Informes / Moderación**, **Análisis Proformas**, **Recepción Bodega** e **Importar MDB**. Al hacer doble clic en un pedido reciente, se abre directamente en el editor **Solicitudes PE / TE (`Ctrl+2`)**.

---

### 2.2 Solicitudes de Importación Planta PE / TE (`Ctrl+2`)
![Solicitudes PE / TE](screenshots/pedidos.png)

- Permite crear **Nuevo** pedido (`PE-xxxxxx` o `TE-xxxxxx` según planta seleccionada, evitando el error lexicográfico histórico) o cambiar a **Modificar Exist.** para editar proformas, costos o cantidades.
- **Editar una línea:** haga doble clic en cualquier celda de la línea o clic derecho y elija **Editar Línea Completa...** (`DetallePedidoDialog`). También puede editar directamente en la grilla **N°, Cód. SAP, Cód. Proveedor, Destino, Proforma, Denominación, Cantidad, Valor y Moneda**, o usar **Subir / Bajar / Duplicar Línea** para reordenar posiciones. Al guardar la solicitud, los cambios en códigos y denominación se sincronizan automáticamente con el catálogo maestro `ITEM`.
- **Remitentes y Destinatarios (`DE / PARA / CC`):** pulse **DE / PARA / CC** (o desde el menú contextual) para revisar o personalizar los firmantes (`DE`), destinatario principal (`PARA`) y copia (`CC`) de la solicitud actual o restaurar los valores predeterminados de la planta.
- En la grilla también se pueden editar directamente Destino, Proforma, Cantidad y Valor. **Actualizar Lista** solicita confirmación si existen cambios pendientes.
- **Panel derecho financiero (3 decimales):** Recalcula automáticamente **Sub-Total Detalle**, **4 costos anexos** (flete, empaque, seguro, otros), cadenas multimoneda (`LIBRAS -> USD -> EURO -> CLP`, `DKK -> USD -> CLP`, directo `USD`/`EURO` -> `CLP`) y **TOTAL EN PESOS (CLP)** a **3 decimales (`0,000`)**.
- **Impresión y Control Documental:** Permite vista previa e **impresión directa GDI+ (Imprimir)** y exportación oficial **Excel** o **PDF** con firmantes configurados.
- **Anular vs Eliminar:** **Anular Pedido** conserva la trazabilidad histórica; **Eliminar Pedido** está bloqueado automáticamente si la solicitud ya tiene recepciones registradas en bodega.

---

### 2.3 Panel de Informes, Moderación y CRUD PE / TE (`Ctrl+3`)
![Informes y Moderación](screenshots/gestion_pedidos.png)

- **Filtro mensual automático por defecto:** Al abrir el módulo (y al pulsar **Limpiar**), la casilla **Fechas** queda **activada** mostrando desde el **1° día del mes en curso hasta la fecha actual (`hoy`)**, pudiendo ajustarse o desactivarse para consultar el histórico completo.
- **Filtros multicriterio instantáneos:** Filtre por Planta (`PE` / `TE`), Estado (`Activo`, `Pendiente`, `Completado`, `Anulado`), Trámite, rango de fechas y búsqueda en vivo sobre N° Solicitud, Proveedor o N° Pedido SAP.
- **Moderación auditada de estados:** Cambie el estado de la solicitud seleccionada con motivo registrado en `audit_log` (`MODERAR_ESTADO`).
- **CRUD e Integración:** Cree (**Nueva PE/TE**), edite en `Ctrl+2` (doble clic o **Editar**), clone hacia PE o TE (**Duplicar**), elimine solicitudes sin ingresos (**Eliminar**) o salte directo a **Recepción** (`Ctrl+5`).
- **Reportes:** Imprima vista consolidada (**Imp. Informe**) o exporte el resultado filtrado a **Inf. Excel** / **Inf. PDF**, además de emitir el documento individual de la solicitud seleccionada.

---

### 2.4 Análisis e Informe de Proformas (`Ctrl+4`)
![Análisis de Proformas](screenshots/proformas.png)

- **Filtros Multicriterio:** Filtre las proformas asociadas a solicitudes PE / TE por **Planta**, **Estado**, **Rango de fechas**, indicador **Con archivo** y búsqueda textual por N° de Proforma, N° Solicitud, Proveedor, N° SAP o Cód. SAP.
- **Vista Maestra-Detalle y KPIs:** Muestra por proforma el pedido vinculado, líneas asociadas, monto original y monto CLP estimado a **3 decimales**, desplegando en el panel inferior el detalle de ítems y adjuntos.
- **Acciones, Reportes y Clic Derecho:** Abra la solicitud vinculada directo en `Ctrl+2`, abra el archivo/carpeta adjunta, ejecute vista previa / impresión GDI+ o exporte el informe corporativo a **Excel** o **PDF**.

---

### 2.5 Cotizaciones (`Ctrl+5`)
![Cotizaciones](screenshots/cotizaciones.png)

- Cree nuevas cotizaciones o seleccione existentes en el desplegable superior.
- Agregue repuestos desde el catálogo (**Agregar Ítem**) o cree repuestos nuevos (**Nuevo Ítem**).
- Adjunte planos, fotos o especificaciones por línea con **Adjuntar Anexo**.
- Exporte en formato oficial **Excel** o **PDF**, o envíe el contenido completo a una solicitud prioritaria con **Pasar a Nuevo Pedido**.

---

### 2.6 Recepción en Bodega (`Ctrl+6`)
![Recepción Bodega](screenshots/recepciones.png)

- Filtre por Planta (`PE` / `TE`), N° Pedido, Proveedor o N° Pedido SAP.
- Asigne o actualice el **N° Pedido SAP** (`4500...`) con **Guardar N° SAP**.
- Seleccione una línea (o haga doble clic) y presione **Registrar Ingreso Bodega** para ingresar entregas parciales o totales; el sistema recalcula automáticamente los estados **Pendiente**, **Parcial** o **Recibido**, o permite exportar a **Excel**.

---

### 2.7 Catálogos y Plantas (`Ctrl+7`)
![Catálogos y Plantas](screenshots/catalogos.png)

Incluye 4 pestañas con carga diferida bajo demanda y búsqueda optimizada:
1. **Maestro de Repuestos (`ITEM`):** Creación, edición, destinos por ítem e historial de costos.
2. **Grupos Operativos:** Creación, renombrado y eliminación de grupos.
3. **Destinos / Máquinas:** Mantenimiento de líneas y equipos productivos.
4. **Plantas y Firmantes (`PE` / `TE`):** Configuración de Gerente de Planta, Sub-Gerente de Mantención, destinatario **PARA** y destinatario **CC** impresos en los reportes oficiales.

---

### 2.8 Auditoría y Migración Access `BDPañol.mdb` (`Ctrl+8`)
![Migración Access](screenshots/migracion_mdb.png)

- **Auditar BD:** Inspecciona las 14 tablas originales de `BDPañol.mdb` sin modificar SQLite, mostrando conteos por tabla y anomalías detectadas.
- **Migrar SQLite WAL:** Ejecuta la importación transaccional hacia SQLite WAL v3 corrigiendo automáticamente las anomalías históricas y dejando traza cuantitativa en **Historial de Importaciones (`import_history`)**.
- Los snapshots de consulta (`CONSULTAS_STOCK_ITEM` e `ITEMS_CONSULTA`) se leen para el conteo, pero no se migran al modelo SQLite; también se informan las filas no mapeables y las relaciones padre inválidas dentro de **Omitidas**.
- El historial muestra `COMPLETADA` solo después del commit y de verificar la integridad SQLite (`quick_check`) y sus relaciones (`foreign_key_check`); ante un fallo, el lote se revierte y queda `FALLIDA`.

---

### 2.9 Seguridad RBAC y Bitácora de Auditoría (`Ctrl+9`)
![Seguridad y Auditoría](screenshots/seguridad.png)

- **Usuarios del Sistema (CRUD Completo):** Búsqueda/filtro por estado, creación, edición de nombre de usuario/datos/rol RBAC, cambio o generación segura de contraseña PBKDF2-SHA256 (**Ver / Generar**), **Desbloquear** bloqueo por intentos fallidos, cambio forzado de clave y **Eliminar** protegido contra auto-eliminación o retiro del último Administrador activo.
- **Perfiles y Permisos RBAC:** Administración granular de los **12** permisos (`PermisoSistema`) sobre perfiles del sistema o perfiles personalizados.
- **Bitácora de Auditoría:** Consulta filtrable por rango de fechas/texto de inicios de sesión, moderaciones, exportaciones, cambios de seguridad y operaciones de negocio, con exportación directa a **Excel**.
