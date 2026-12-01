# Manual Funcional de Usuario — Solicitud de Importaciones v1.0.0

## 1. Inicio de Sesión y Configuración de Base de Datos

![Inicio de Sesión](screenshots/login.png)

1. Al iniciar el sistema tras el arranque **Splash**, ingrese usuario y contraseña.
   - Credencial inicial administrativa de instalación nueva: **`barriagada` / `Cambiaso`** (`barriagada` se recuerda en configuración local). Se recomienda actualizar la contraseña desde el botón **Clave** en la barra superior.
2. Si necesita apuntar a una base SQLite distinta o validar conectividad/respaldo en caliente, pulse **Base de Datos** antes de ingresar o desde la barra superior como Administrador.

---

## 2. Módulos del Sistema

### 2.1 Dashboard Ejecutivo (`Ctrl+1`)
![Dashboard Ejecutivo](screenshots/dashboard.png)

Presenta en tiempo real los 5 indicadores clave: **Maestro de Repuestos**, **Ítems Críticos SAP (Stock Libre < Stock Mínimo)**, **Solicitudes Activas (PE/TE)**, **Líneas Pendientes de Ingreso** y **Monto Activo Acumulado (CLP)**, además de accesos directos y la tabla de pedidos recientes (doble clic abre el pedido en Recepción Bodega).

---

### 2.2 Consulta SAP P020 (`Ctrl+2`)
![Consulta SAP P020](screenshots/consulta_sap.png)

- **Importar P020:** Permite seleccionar un archivo `.xls`, `.xlsx` o `.csv` generado desde SAP (`ZMM_PAP`), creando una nueva instantánea consultable al instante.
- **Filtros dinámicos:** Búsqueda por Consulta histórica, Grupo operativo (`GRUPOS`), Campo (`CodSap`, `CodProveedor`, `Descripcion`), además de **Críticos** y **Pendientes**.
- **Flujo directo:** Marque con la casilla **Sel** uno o varios repuestos y utilice **A Cotización**, **A Nuevo Pedido** o **A Modificar Pedido** en la barra inferior.
- **Reportes:** Exporte el listado de pendientes a **Excel** o **PDF**.

---

### 2.3 Cotizaciones (`Ctrl+3`)
![Cotizaciones](screenshots/cotizaciones.png)

- Cree nuevas cotizaciones o seleccione existentes en el desplegable superior.
- Agregue repuestos desde el catálogo (**Agregar Ítem**) o cree repuestos nuevos (**Nuevo Ítem**).
- Adjunte planos, fotos o especificaciones por línea con **Adjuntar Anexo**.
- Exporte directamente en formato oficial **Excel** o **PDF**, o envíe el contenido completo a una solicitud de importación con **Pasar a Nuevo Pedido**.

---

### 2.4 Solicitudes de Importación Planta PE / TE (`Ctrl+4`)
![Solicitudes PE / TE](screenshots/pedidos.png)

- Permite crear **Nuevo** pedido (`PE-xxxxxx` o `TE-xxxxxx` según planta seleccionada, evitando el error lexicográfico histórico) o cambiar a **Modificar Exist.** para editar proformas, costos o cantidades.
- **Panel derecho financiero:** Recalcula automáticamente **Sub-Total Detalle**, **4 costos anexos** (flete, empaque, seguro, otros), cadenas multimoneda (`LIBRAS -> USD -> EURO -> CLP`, `DKK -> USD -> CLP`, directo `USD`/`EURO` -> `CLP`) y **TOTAL EN PESOS**.
- **Control documental:** Exporte la solicitud oficial de Planta PE o Planta TE en **Excel** o **PDF** con firmantes configurados.
- **Anular vs Eliminar:** **Anular Pedido** conserva la trazabilidad histórica; **Eliminar Pedido** está bloqueado automáticamente si la solicitud ya tiene recepciones registradas en bodega.

---

### 2.5 Recepción en Bodega (`Ctrl+5`)
![Recepción Bodega](screenshots/recepciones.png)

- Filtre por Planta (`PE` / `TE`), N° Pedido, Proveedor o N° Pedido SAP.
- Asigne o actualice el **N° Pedido SAP** (`4500...`) con **Guardar N° SAP**.
- Seleccione una línea (o haga doble clic) y presione **Registrar Ingreso Bodega** para ingresar entregas parciales o totales; el sistema recalcula automáticamente los estados **Pendiente**, **Parcial** o **Recibido**, permitiendo también ajustar estado manualmente o exportar a **Excel**.

---

### 2.6 Catálogos y Plantas (`Ctrl+6`)
![Catálogos y Plantas](screenshots/catalogos.png)

Incluye 4 pestañas de administración maestra:
1. **Maestro de Repuestos (`ITEM`):** Creación, edición, destinos por ítem e historial de costos.
2. **Grupos Operativos:** Creación, renombrado y eliminación de grupos.
3. **Destinos / Máquinas:** Mantenimiento de líneas y equipos productivos.
4. **Plantas y Firmantes (`PE` / `TE`):** Configuración de Gerente de Planta, Sub-Gerente de Mantención, destinatario **PARA** y destinatario **CC** impresos en los reportes oficiales.

---

### 2.7 Auditoría y Migración Access `BDPañol.mdb` (`Ctrl+7`)
![Migración Access](screenshots/migracion_mdb.png)

- **Auditar BD:** Inspecciona las 14 tablas originales de `BDPañol.mdb` sin modificar SQLite, mostrando conteos por tabla y anomalías detectadas.
- **Migrar SQLite WAL:** Ejecuta la importación transaccional completa corrigiendo automáticamente las anomalías históricas y dejando traza cuantitativa en **Historial de Importaciones (`import_history`)**.

---

### 2.8 Seguridad RBAC y Bitácora de Auditoría (`Ctrl+8`)
![Seguridad y Auditoría](screenshots/seguridad.png)

- **Usuarios del Sistema:** Creación, activación/desactivación, reseteo de contraseñas PBKDF2-SHA256 y cambio forzado de clave.
- **Perfiles y Permisos RBAC:** Administración granular de los 13 permisos (`PermisoSistema`) sobre perfiles del sistema o perfiles personalizados.
- **Bitácora de Auditoría:** Consulta filtrable por rango de fechas/texto de inicios de sesión, exportaciones, cambios de seguridad y operaciones de negocio, con exportación directa a **Excel**.
