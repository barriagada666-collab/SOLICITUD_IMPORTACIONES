# Auditoría Integral de Base de Datos (`BDPañol.mdb`) y Macros Legacy VBA

## 1. Alcance Auditado

Durante el análisis de origen se inspeccionaron en modo **solo lectura**:

1. **Cadena OLE DB legacy (`legacy/conexion.udl`)**:
   - Proveedor configurado: `Microsoft.ACE.OLEDB.16.0` (y alternativa comentada `Microsoft.Jet.OLEDB.4.0`).
   - Origen productivo: `\\fileserverp\Comunes\Aplicaciones_PE\STOCK PAÑOL\BDPañol.mdb`.
2. **Libro principal con macros (`legacy/Generacion de pedidos Repuestos P020.xls`)**:
   - Formularios VBA analizados: `Gestion_items.frm`, `frdestinos.frm`, `frlista.frm`, `frPedidos.frm`, `fringreso.frm`, `frvalor.frm`.
   - Módulos estándar y eventos: `Conexion.bas`, `CRG.bas`, `Insert.bas`, `Update.bas`, `Delete.bas`, `ThisWorkbook.cls`, `Hoja1.cls`.
   - Complemento operativo de bodega analizado en servidor: `Recepcion De Importaciones P020.xls` y planilla origen SAP `P020.xls`.
3. **Plantillas corporativas de impresión (`legacy/Plantilla Solicitud *.xls`)**:
   - `Plantilla Solicitud Cotizacion.xls`
   - `Plantilla Solicitud Pendientes.xls`
   - `Plantilla Solicitud Planta PE.xls`
   - `Plantilla Solicitud Planta TE.xls`

---

## 2. Inventario Exacto de Tablas Migradas desde `BDPañol.mdb`

Auditoría ejecutada con `MdbMigrationService` (respaldo automático SysWOW64 OLE DB 32 bits):

| Tabla Microsoft Access | Registros Auditados | Tabla Destino SQLite WAL v4 | Rol en el Negocio |
| :--- | ---: | :--- | :--- |
| `ITEM` | 8.982 | `items` | Maestro de repuestos (Cod. SAP, Cod. Proveedor, Días stock/entrega, Prioridad) |
| `COSTOS_ITEM` | 8.130 | `costos_item` | Histórico de precios unitarios por ítem y moneda |
| `GRUPOS` | 51 | `grupos` | Agrupaciones lógicas por máquina o proveedor |
| `GRUPOS_ITEM` | 2.613 | `grupos_item` | Relación N:M entre grupos y repuestos |
| `DESTINO_ITEM` | 149 | `destinos` | Catálogo de máquinas, líneas y centros de costo |
| `DESTINOS_ITEM` | 291 | `item_destinos` | Asociación de repuestos a destinos productivos |
| `CONSULTAS_STOCK_ITEM` | 31 | `consultas_stock` | Cabecera histórica de cargas SAP ZMM_PAP (`P020`) |
| `ITEMS_CONSULTA` | 32.143 | `items_consulta` | Instantáneas de stock mínimo, máximo, libre y sugerido |
| `COTIZACIONES` | 15 | `cotizaciones` | Cabecera de solicitudes de cotización a proveedores |
| `DETALLE_COTIZACION` | 165 | `detalle_cotizacion` | Ítems cotizados y archivos adjuntos |
| `PEDIDOS` | 1.315 | `pedidos` | Solicitudes formales de importación Planta `PE` y Planta `TE` |
| `DETALLE_PEDIDO` | 7.938 | `detalle_pedido` | Líneas valorizadas, proformas y estado de recepción |
| `ITEM_RECIBIDOS` | 13 | `item_recibidos` | Registros parciales de ingreso físico en bodega |
| `PEDIDO_PROFORMA` | 132 | `pedido_proforma` | Trazabilidad de documentos proforma asociados a pedidos |

---

## 3. Anomalías Históricas Detectadas y Saneamiento Automático

Al migrar hacia **SQLite WAL v4**, el motor `DomainNormalizer` + `MdbMigrationService` corrige **9.355 anomalías reales** registradas en el historial 2010–2026:

1. **Bug de correlativo lexicográfico VBA (`Bid_pedidos`)**:
   - VBA calculaba `MAX(Right(id_pedido, Len-3))` como cadena de texto y mantenía outliers históricos de 7 cifras (`PE-1111397`, `TE-1111406`) tras el salto posterior a `999`.
   - **Corrección:** `DomainNormalizer.BuildNextOrderId` evalúa numéricamente la serie operativa normal (`< 1.000.000`), generando secuencialmente `PE-111445` / `TE-111445` tras `PE-111444` y `TE-111443`.
2. **32 líneas huérfanas en `DETALLE_PEDIDO`**:
   - Líneas cuyo `id_pedido` padre había sido eliminado manualmente en Access (`7.938` en MDB vs `7.906` líneas válidas con integridad referencial en SQLite).
   - **Corrección:** Omitidas con registro explícito en `import_history` y reporte previo en auditoría (`DetallePedidosHuerfanos = 32`).
3. **Literal `"cod sap"` en `COSTOS_ITEM.COD_SAP`**:
   - Un error de macro VBA insertaba el texto literal `"cod sap"` en lugar del código SAP del ítem.
   - **Corrección:** Resolución cruzada automática desde el maestro `ITEM.COD_SAP` por `ID_ITEM`.
4. **Inversión de tasas CLP y total (pedidos 2013–2019)**:
   - Registros históricos antiguos guardaban `Total_pesos = 1`, almacenando el total en CLP dentro de `USD_CLP_observado` y la tasa de cambio dentro de `usd_euro_observado`.
   - **Corrección:** `DomainNormalizer.NormalizeLegacyOrderRates` detecta la firma (`Total_pesos ≈ 1` con `USD_CLP > 10.000`) y restaura `TasaClp` y `TotalPesos`.
5. **Artefacto `"0:00:00"` en `n_pedido_sap` y fechas nulas antiguas**:
   - Limpieza mediante `DomainNormalizer.CleanLegacySapOrder` y asignación de respaldo histórico `2010-01-01` para órdenes legacy antiguas sin fecha (evitando que filas vacías como `TE-226` / `PE-257` desplazaran a `PE-111444`).
6. **Eliminación de riesgo de inyección SQL y eliminación accidental en VBA**:
   - Toda consulta en `SqliteImportacionesRepository` usa parámetros `@param` vinculados y borrado físico protegido (`DeletePedidoControladoAsync` prohíbe borrar si existen recepciones en `item_recibidos`).
