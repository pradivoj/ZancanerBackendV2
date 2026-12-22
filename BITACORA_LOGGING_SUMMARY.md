# Resumen de Logs agregados a la Bitácora (DB) para Pedidos de Venta

## Registros de Sincronización de Órdenes

### 1. **TOTVS_ORDERS_REQUEST**
- **Cuándo:** Al inicio de la solicitud a TOTVS para obtener órdenes
- **Datos:** URL y cuerpo de la solicitud (fecha)
- **Ejemplo:** `Requesting orders for date 2026-09-25 from https://...`

### 2. **TOTVS_ORDERS_RESPONSE**
- **Cuándo:** Después de recibir la respuesta de TOTVS
- **Datos:** Respuesta JSON (primeros 2000 caracteres si es muy grande)
- **Ejemplo:** `Orders response for 2026-09-25`

### 3. **TOTVS_ORDER_HEADER_SAVED** ? [NUEVO]
- **Cuándo:** Después de guardar la cabecera de cada pedido
- **Datos Incluidos:**
  - Número de orden (C5_NUM)
  - Cliente (C5_CLIENTE)
  - Descripción del cliente (C5_XNOME)
  - Fecha de emisión (C5_EMISSAO)
  - Moneda (MONEDA)
  - Vendedor (C5_VEND1)
- **Ejemplo:** `ORDER_NUMBER=000001 | CLIENTE=000805 | CLIENTE_DESC=PAPELERA ALMAFUERTE S.A. | EMISION=2023-08-01 | MONEDA=1 - $ | VENDEDOR=000007`

### 4. **TOTVS_ORDER_ITEM_SAVED** ? [NUEVO]
- **Cuándo:** Después de guardar cada item del pedido
- **Datos Incluidos (por cada línea):**
  - Número de línea (LINEA)
  - Código de producto (PRODUCTO)
  - Descripción del producto (DESCRIPCION)
  - Cantidad vendida (QTD)
  - Unidad de medida (UM)
  - Valor total (VALOR)
  - Fecha de entrega (ENTREG)
- **Ejemplo:** `Order 000001 - LINEA=01 | PRODUCTO=VBMP0644001 | DESCRIPCION=REZAGO DE PAPEL | QTD=10000000 | UM=KG | VALOR=1000000 | ENTREG=2026-08-06`

### 5. **TOTVS_ORDER_WITH_ITEMS_SAVED** ? [NUEVO]
- **Cuándo:** Después de guardar todos los items de un pedido
- **Datos Incluidos:**
  - Número de orden (ORDER_NUMBER)
  - Cliente (CLIENTE)
  - Cantidad total de items guardados (ITEMS_COUNT)
  - Valor total del pedido (TOTAL_VALUE)
- **Ejemplo:** `ORDER_NUMBER=000001 | CLIENTE=000805 | ITEMS_COUNT=4 | TOTAL_VALUE=4000000`

### 6. **TOTVS_ORDER_NO_ITEMS_WARNING** ? [NUEVO]
- **Cuándo:** Si un pedido no tiene items (caso excepcional)
- **Datos:** Número de orden que no tiene items
- **Ejemplo:** `Order 000123 has no items`

### 7. **TOTVS_ORDER_ITEM_ERROR** ? [NUEVO]
- **Cuándo:** Si hay error al guardar un item
- **Datos:** Número de orden, línea del item y mensaje de error
- **Stack trace:** Incluido en el campo de detalle

### 8. **TOTVS_SYNC_ORDERS_SUCCESS** [MEJORADO]
- **Cuándo:** Al completar la sincronización de órdenes para una fecha
- **Datos (ahora incluye):**
  - Cantidad de órdenes sincronizadas
  - Cantidad TOTAL de items en todas las órdenes
  - Valor TOTAL de todas las órdenes
- **Ejemplo:** `Synced 12 orders from TOTVS for date 2026-09-25 with 45 total items and total value 15500000`

### 9. **TOTVS_SYNC_ORDER_ERROR** [EXISTENTE]
- **Cuándo:** Si hay error al guardar una orden completa
- **Datos:** Número de orden, mensaje de error y payload completo

## Flujo de Logging por Orden

Para cada orden procesada, la bitácora ahora registra:

```
1. TOTVS_ORDERS_REQUEST        ? Solicitud a TOTVS
2. TOTVS_ORDERS_RESPONSE       ? Respuesta JSON de TOTVS
3. ?? TOTVS_ORDER_HEADER_SAVED ? Cabecera de orden #1 guardada
4. ?? TOTVS_ORDER_ITEM_SAVED   ? Item 01 de orden #1 guardado
5. ?? TOTVS_ORDER_ITEM_SAVED   ? Item 02 de orden #1 guardado
6. ?? TOTVS_ORDER_ITEM_SAVED   ? Item 03 de orden #1 guardado
7. ?? TOTVS_ORDER_WITH_ITEMS_SAVED ? Resumen de orden #1 (3 items)
8. ?? TOTVS_ORDER_HEADER_SAVED ? Cabecera de orden #2 guardada
9. ?? TOTVS_ORDER_ITEM_SAVED   ? Item 01 de orden #2 guardado
10. ?? TOTVS_ORDER_WITH_ITEMS_SAVED ? Resumen de orden #2 (1 item)
11. ... (más órdenes)
12. TOTVS_SYNC_ORDERS_SUCCESS  ? Resumen final de sincronización
```

## Tabla de Bitácora

| ID_LOG | LogType | Description | CorrelationId | DetailText | CreatedAt |
|--------|---------|-------------|---------------|-----------|-----------|
| 123 | TOTVS_ORDERS_REQUEST | Requesting orders for date 2026-09-25... | abc-def-123 | {"params":...} | 2026-09-25 10:30:00 |
| 124 | TOTVS_ORDER_HEADER_SAVED | ORDER_NUMBER=000001 \| CLIENTE=000805... | abc-def-123 | | 2026-09-25 10:30:05 |
| 125 | TOTVS_ORDER_ITEM_SAVED | Order 000001 - LINEA=01 \| PRODUCTO=VBMP... | abc-def-123 | | 2026-09-25 10:30:06 |
| 126 | TOTVS_ORDER_ITEM_SAVED | Order 000001 - LINEA=02 \| PRODUCTO=VBMP... | abc-def-123 | | 2026-09-25 10:30:06 |
| 127 | TOTVS_ORDER_WITH_ITEMS_SAVED | ORDER_NUMBER=000001 \| ITEMS_COUNT=2... | abc-def-123 | | 2026-09-25 10:30:06 |
| 128 | TOTVS_SYNC_ORDERS_SUCCESS | Synced 12 orders from TOTVS for date 2026-09-25 with 45 total items and total value 15500000 | abc-def-123 | | 2026-09-25 10:30:10 |

## Ventajas de este nuevo logging

? **Trazabilidad completa** - Puedes ver exactamente qué órdenes e items fueron sincronizados  
? **Detección de errores** - Identificas rápidamente si hay problemas con items específicos  
? **Auditoría** - Registro histórico de todas las sincronizaciones  
? **Análisis** - Puedes consultar por fecha, orden, cliente, etc.  
? **Debugging** - CorrelationId permite rastrear todas las operaciones relacionadas  

## Consultas útiles para la bitácora

```sql
-- Ver todas las órdenes sincronizadas en una fecha
SELECT * FROM DB_LOG 
WHERE LogType IN ('TOTVS_ORDER_HEADER_SAVED', 'TOTVS_ORDER_ITEM_SAVED', 'TOTVS_ORDER_WITH_ITEMS_SAVED')
AND CAST(CreatedAt AS DATE) = '2026-09-25'
ORDER BY CreatedAt;

-- Ver resumen de sincronización por fecha
SELECT CAST(CreatedAt AS DATE) as Fecha, 
       COUNT(DISTINCT CASE WHEN LogType = 'TOTVS_ORDER_HEADER_SAVED' THEN ID_LOG END) as TotalOrdenes,
       COUNT(DISTINCT CASE WHEN LogType = 'TOTVS_ORDER_ITEM_SAVED' THEN ID_LOG END) as TotalItems
FROM DB_LOG
WHERE LogType IN ('TOTVS_ORDER_HEADER_SAVED', 'TOTVS_ORDER_ITEM_SAVED')
GROUP BY CAST(CreatedAt AS DATE)
ORDER BY Fecha DESC;

-- Ver items de una orden específica
SELECT * FROM DB_LOG 
WHERE LogType = 'TOTVS_ORDER_ITEM_SAVED'
AND Description LIKE '%Order 000001%'
ORDER BY CreatedAt;

-- Ver errores en la sincronización
SELECT * FROM DB_LOG 
WHERE LogType IN ('TOTVS_ORDER_ITEM_ERROR', 'TOTVS_SYNC_ORDER_ERROR')
ORDER BY CreatedAt DESC;
```
