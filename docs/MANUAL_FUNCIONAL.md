# Manual Funcional de Usuario — Solicitud de Importaciones v1.2.0

## 1. Inicio de Sesión, SAP PRD y Menús Contextuales

| Inicio de Sesión | Conexión SAP PRD (`DPAPI`) | Visualizador Corporativo (`Clic Derecho`) |
| :---: | :---: | :---: |
| ![Inicio de Sesión](screenshots/login.png) | ![Conexión SAP PRD](screenshots/sap_conexion.png) | ![Visualizador](screenshots/entity_preview.png) |

1. Al iniciar el sistema tras el arranque **Splash**, ingrese usuario y contraseña.
   - Credencial inicial administrativa de instalación nueva: **`barriagada` / `Cambias0`** (`barriagada` se recuerda en configuración local). Se recomienda actualizar periódicamente la contraseña desde el botón **Clave** en la barra superior o en **Seguridad y Auditoría (`Ctrl+9`)**.
2. Si necesita apuntar a una base SQLite distinta o validar conectividad/respaldo en caliente, pulse **Base de Datos** antes de ingresar o **Base SQLite** desde la barra superior como Administrador.
3. Pulse **SAP PRD** en la barra superior (o desde Consulta SAP P020) para validar conectividad TCP (`192.168.3.87:3201`), guardar opcionalmente su clave SAP cifrada localmente con **Windows DPAPI** o abrir la transacción `ZMM_PAP` en SAP GUI.
4. **Clic Derecho en Todo el Sistema:** En cualquier grilla o formulario (incluidos diálogos de costos, destinos, ingresos, catálogos, migración y seguridad) puede hacer **clic derecho** para acceder al instante a **Visualizar Ficha / Detalle...** (`EntityPreviewDialog`), **Previsualizar Impresión...**, **Imprimir Directo...**, operaciones **CRUD completas** según perfil RBAC y copia rápida al portapapeles.

---

## 2. Módulos del Sistema (Orden Prioritario PE / TE)

### 2.1 Dashboard Ejecutivo (`Ctrl+1`)
![Dashboard Ejecutivo](screenshots/dashboard.png)

Presenta en tiempo real los 5 indicadores clave: **Maestro de Repuestos**, **Ítems Críticos SAP (Stock Libre < Stock Mínimo)**, **Solicitudes Activas (PE/TE)**, **Líneas Pendientes de Ingreso** y **Monto Activo Acumulado (CLP)**, junto con accesos directos prioritarios hacia **Nueva Solicitud PE/TE**, **Informes y Moderación**, **Consulta SAP P020**, **Recepción Bodega** e **Importar BDPañol.mdb**. Al hacer doble clic en un pedido reciente, se abre directamente en el editor **Solicitudes PE / TE (`Ctrl+2`)**.

---

### 2.2 Solicitudes de Importación Planta PE / TE (`Ctrl+2`)
![Solicitudes PE / TE](screenshots/pedidos.png)

- Permite crear **Nuevo** pedido (`PE-xxxxxx` o `TE-xxxxxx` según planta seleccionada, evitando el error lexicográfico histórico) o cambiar a **Modificar Exist.** para editar proformas, costos o cantidades.
- **Panel derecho financiero:** Recalcula automáticamente **Sub-Total Detalle**, **4 costos anexos** (flete, empaque, seguro, otros), cadenas multimoneda (`LIBRAS -> USD -> EURO -> CLP`, `DKK -> USD -> CLP`, directo `USD`/`EURO` -> `CLP`) y **TOTAL EN PESOS**.
- **Impresión y Control Documental:** Permite vista previa e **impresión directa GDI+ (Imprimir)** y exportación oficial **Excel** o **PDF** con firmantes configurados.
- **Anular vs Eliminar:** **Anular Pedido** conserva la trazabilidad histórica; **Eliminar Pedido** está bloqueado automáticamente si la solicitud ya tiene recepciones registradas en bodega.

---

### 2.3 Panel de Informes, Moderación y CRUD PE / TE (`Ctrl+3`)
![Informes y Moderación](screenshots/gestion_pedidos.png)

- **Filtros multicriterio instantáneos:** Filtre por Planta (`PE` / `TE`), Estado (`Activo`, `Pendiente`, `Completado`, `Anulado`), Trámite, rango de fechas y búsqueda en vivo sobre N° Solicitud, Proveedor o N° Pedido SAP.
- **Moderación auditada de estados:** Cambie el estado de la solicitud seleccionada con motivo registrado en `audit_log` (`MODERAR_ESTADO`).
- **CRUD e Integración:** Cree (**Nueva PE/TE**), edite en `Ctrl+2` (doble clic o **Editar**), clone hacia PE o TE (**Duplicar**), elimine solicitudes sin ingresos (**Eliminar**) o salte directo a **Recepción** (`Ctrl+6`).
- **Reportes:** Imprima vista consolidada (**Imp. Informe**) o exporte el resultado filtrado a **Inf. Excel** / **Inf. PDF**, además de emitir el documento individual de la solicitud seleccionada.

---

### 2.4 Consulta SAP P020 (`Ctrl+4`)
![Consulta SAP P020](screenshots/consulta_sap.png)

- **Importar P020 / Abrir SAP PRD:** Cargue planillas `.xls`, `.xlsx` o `.csv` generadas desde `ZMM_PAP` o configure la conexión directa en **SAP PRD**.
- **Filtros dinámicos en vivo:** Búsqueda con respuesta instantánea por Consulta histórica, Grupo operativo (`GRUPOS`), Campo (`CodSap`, `CodProveedor`, `Descripcion`), **Críticos** y **Pendientes**.
- **Flujo directo:** Marque con **Sel** uno o varios repuestos y utilice **A Cotización**, **A Nuevo Pedido** o **A Modificar Pedido**. Exporte pendientes a **Excel** o **PDF**.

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
- **Migrar SQLite WAL:** Ejecuta la importación transaccional completa corrigiendo automáticamente las anomalías históricas y dejando traza cuantitativa en **Historial de Importaciones (`import_history`)**.

---

### 2.9 Seguridad RBAC y Bitácora de Auditoría (`Ctrl+9`)
![Seguridad y Auditoría](screenshots/seguridad.png)

- **Usuarios del Sistema:** Creación, activación/desactivación, reseteo de contraseñas PBKDF2-SHA256 y cambio forzado de clave.
- **Perfiles y Permisos RBAC:** Administración granular de los 13 permisos (`PermisoSistema`) sobre perfiles del sistema o perfiles personalizados.
- **Bitácora de Auditoría:** Consulta filtrable por rango de fechas/texto de inicios de sesión, moderaciones, exportaciones, cambios de seguridad y operaciones de negocio, con exportación directa a **Excel**.
