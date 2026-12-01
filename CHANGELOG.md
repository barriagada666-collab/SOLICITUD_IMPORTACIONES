# Registro de Cambios (Changelog)

Todas las modificaciones relevantes de **Solicitud de Importaciones** se documentan en este archivo siguiendo [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y [Versionado Semántico](https://semver.org/lang/es/).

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
