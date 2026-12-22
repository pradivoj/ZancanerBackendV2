-- =============================================
-- TOTVS Synchronization - Queries de Verificación
-- =============================================

USE [LAFScrap]
GO

-- =============================================
-- CONSULTAS DE VERIFICACIÓN
-- =============================================

-- 1. Ver productos sincronizados
SELECT TOP 100
    Id,
    B1_COD AS [Código],
    B1_DESC AS [Descripción],
    B1_XCODCLI AS [Cód. Cliente],
    B1_UM AS [Unidad],
    B1_XFAMILI AS [Familia],
    LastSyncDate AS [Última Sync],
    LastSyncCorrelationId AS [Correlation ID],
    CreatedDate AS [Fecha Creación]
FROM TOTVSProducts
ORDER BY LastSyncDate DESC;

-- 2. Ver clientes sincronizados
SELECT TOP 100
    Id,
    A1_COD AS [Código],
    A1_LOJA AS [Tienda],
    A1_NOME AS [Nombre],
    A1_NREDUZ AS [Nombre Fantasía],
    A1_CGC AS [CUIT],
    A1_EMAIL AS [Email],
    A1_MUN AS [Ciudad],
    LastSyncDate AS [Última Sync],
    LastSyncCorrelationId AS [Correlation ID],
    CreatedDate AS [Fecha Creación]
FROM TOTVSCustomers
ORDER BY LastSyncDate DESC;

-- 3. Ver pedidos sincronizados
SELECT TOP 100
    Id,
    C5_NUM AS [Número Pedido],
    C5_EMISSAO AS [Fecha Emisión],
    C5_CLIENTE AS [Cliente],
    RazonSocial AS [Razón Social],
    C5_XOCCLI AS [OC Cliente],
    C5_FECENT AS [Fecha Entrega],
    LastSyncDate AS [Última Sync],
    LastSyncCorrelationId AS [Correlation ID],
    CreatedDate AS [Fecha Creación]
FROM TOTVSOrders
ORDER BY LastSyncDate DESC;

-- =============================================
-- ESTADÍSTICAS
-- =============================================

-- 4. Conteo por tabla
SELECT 'Productos' AS Entidad, COUNT(*) AS Total FROM TOTVSProducts
UNION ALL
SELECT 'Clientes', COUNT(*) FROM TOTVSCustomers
UNION ALL
SELECT 'Pedidos', COUNT(*) FROM TOTVSOrders;

-- 5. Registros sincronizados hoy
SELECT 
    'Productos' AS Entidad,
    COUNT(*) AS [Hoy],
    (SELECT COUNT(*) FROM TOTVSProducts) AS Total
FROM TOTVSProducts
WHERE CAST(LastSyncDate AS DATE) = CAST(GETDATE() AS DATE)

UNION ALL

SELECT 
    'Clientes',
    COUNT(*),
    (SELECT COUNT(*) FROM TOTVSCustomers)
FROM TOTVSCustomers
WHERE CAST(LastSyncDate AS DATE) = CAST(GETDATE() AS DATE)

UNION ALL

SELECT 
    'Pedidos',
    COUNT(*),
    (SELECT COUNT(*) FROM TOTVSOrders)
FROM TOTVSOrders
WHERE CAST(LastSyncDate AS DATE) = CAST(GETDATE() AS DATE);

-- 6. Últimas sincronizaciones por CorrelationId
SELECT 
    'Productos' AS Entidad,
    LastSyncCorrelationId AS [Correlation ID],
    COUNT(*) AS Registros,
    MAX(LastSyncDate) AS [Fecha Sync]
FROM TOTVSProducts
WHERE LastSyncCorrelationId IS NOT NULL
GROUP BY LastSyncCorrelationId

UNION ALL

SELECT 
    'Clientes',
    LastSyncCorrelationId,
    COUNT(*),
    MAX(LastSyncDate)
FROM TOTVSCustomers
WHERE LastSyncCorrelationId IS NOT NULL
GROUP BY LastSyncCorrelationId

UNION ALL

SELECT 
    'Pedidos',
    LastSyncCorrelationId,
    COUNT(*),
    MAX(LastSyncDate)
FROM TOTVSOrders
WHERE LastSyncCorrelationId IS NOT NULL
GROUP BY LastSyncCorrelationId

ORDER BY [Fecha Sync] DESC;

-- =============================================
-- CONSULTAS DETALLADAS
-- =============================================

-- 7. Ver items de un pedido específico (del JSON)
DECLARE @OrderNumber NVARCHAR(50) = '000123'; -- Cambiar por número de pedido

SELECT 
    C5_NUM AS [Número Pedido],
    C5_CLIENTE AS [Cliente],
    RazonSocial AS [Razón Social],
    C5_XOCCLI AS [OC Cliente],
    ItemsJson AS [Items (JSON)]
FROM TOTVSOrders
WHERE C5_NUM = @OrderNumber;

-- 8. Productos por familia
SELECT 
    B1_XFAMILI AS Familia,
    COUNT(*) AS Cantidad,
    MAX(LastSyncDate) AS [Última Actualización]
FROM TOTVSProducts
GROUP BY B1_XFAMILI
ORDER BY Cantidad DESC;

-- 9. Clientes por ciudad
SELECT 
    A1_MUN AS Ciudad,
    COUNT(*) AS Cantidad,
    MAX(LastSyncDate) AS [Última Actualización]
FROM TOTVSCustomers
GROUP BY A1_MUN
ORDER BY Cantidad DESC;

-- 10. Pedidos por cliente
SELECT 
    C5_CLIENTE AS [Código Cliente],
    RazonSocial AS [Razón Social],
    COUNT(*) AS [Total Pedidos],
    MAX(C5_EMISSAO) AS [Último Pedido]
FROM TOTVSOrders
GROUP BY C5_CLIENTE, RazonSocial
ORDER BY [Total Pedidos] DESC;

-- =============================================
-- BÚSQUEDAS
-- =============================================

-- 11. Buscar producto por código
DECLARE @ProductCode NVARCHAR(50) = 'PROD001'; -- Cambiar por código real

SELECT *
FROM TOTVSProducts
WHERE B1_COD = @ProductCode
   OR B1_XCODCLI = @ProductCode;

-- 12. Buscar cliente por CUIT
DECLARE @CUIT NVARCHAR(50) = '30123456789'; -- Cambiar por CUIT real

SELECT *
FROM TOTVSCustomers
WHERE A1_CGC = @CUIT;

-- 13. Buscar pedidos por OC de cliente
DECLARE @OCCliente NVARCHAR(50) = 'OC-2026-001'; -- Cambiar por OC real

SELECT *
FROM TOTVSOrders
WHERE C5_XOCCLI = @OCCliente;

-- =============================================
-- MANTENIMIENTO
-- =============================================

-- 14. Ver registros sin sincronizar (nunca sincronizados)
SELECT 'Productos' AS Entidad, COUNT(*) AS [Sin Sync]
FROM TOTVSProducts
WHERE LastSyncDate IS NULL
UNION ALL
SELECT 'Clientes', COUNT(*)
FROM TOTVSCustomers
WHERE LastSyncDate IS NULL
UNION ALL
SELECT 'Pedidos', COUNT(*)
FROM TOTVSOrders
WHERE LastSyncDate IS NULL;

-- 15. Registros antiguos (más de 90 días sin actualizar)
SELECT 
    'Productos' AS Entidad,
    COUNT(*) AS [Más de 90 días]
FROM TOTVSProducts
WHERE LastSyncDate < DATEADD(DAY, -90, GETDATE())

UNION ALL

SELECT 
    'Clientes',
    COUNT(*)
FROM TOTVSCustomers
WHERE LastSyncDate < DATEADD(DAY, -90, GETDATE())

UNION ALL

SELECT 
    'Pedidos',
    COUNT(*)
FROM TOTVSOrders
WHERE LastSyncDate < DATEADD(DAY, -90, GETDATE());

-- =============================================
-- LIMPIEZA (¡USAR CON CUIDADO!)
-- =============================================

-- 16. ELIMINAR todos los productos (DESCOMENTAR PARA USAR)
-- DELETE FROM TOTVSProducts;

-- 17. ELIMINAR todos los clientes (DESCOMENTAR PARA USAR)
-- DELETE FROM TOTVSCustomers;

-- 18. ELIMINAR todos los pedidos (DESCOMENTAR PARA USAR)
-- DELETE FROM TOTVSOrders;

-- 19. ELIMINAR registros antiguos (más de 1 año)
-- DELETE FROM TOTVSProducts WHERE LastSyncDate < DATEADD(YEAR, -1, GETDATE());
-- DELETE FROM TOTVSCustomers WHERE LastSyncDate < DATEADD(YEAR, -1, GETDATE());
-- DELETE FROM TOTVSOrders WHERE LastSyncDate < DATEADD(YEAR, -1, GETDATE());

-- =============================================
-- ANÁLISIS DE DATOS
-- =============================================

-- 20. Productos más actualizados
SELECT TOP 10
    B1_COD AS [Código],
    B1_DESC AS [Descripción],
    LastSyncDate AS [Última Sync],
    DATEDIFF(HOUR, CreatedDate, LastSyncDate) AS [Horas desde creación]
FROM TOTVSProducts
WHERE LastSyncDate IS NOT NULL
ORDER BY LastSyncDate DESC;

-- 21. Frecuencia de sincronización por día
SELECT 
    CAST(LastSyncDate AS DATE) AS Fecha,
    COUNT(*) AS [Registros Sincronizados]
FROM (
    SELECT LastSyncDate FROM TOTVSProducts WHERE LastSyncDate IS NOT NULL
    UNION ALL
    SELECT LastSyncDate FROM TOTVSCustomers WHERE LastSyncDate IS NOT NULL
    UNION ALL
    SELECT LastSyncDate FROM TOTVSOrders WHERE LastSyncDate IS NOT NULL
) AS AllSyncs
GROUP BY CAST(LastSyncDate AS DATE)
ORDER BY Fecha DESC;

-- 22. Ver estructura completa de un pedido con sus items
SELECT 
    o.C5_NUM AS [Pedido],
    o.C5_CLIENTE AS [Cliente],
    o.RazonSocial AS [Razón Social],
    o.C5_EMISSAO AS [Fecha],
    o.C5_XOCCLI AS [OC Cliente],
    o.ItemsJson AS [Items JSON]
FROM TOTVSOrders o
WHERE o.LastSyncDate = (SELECT MAX(LastSyncDate) FROM TOTVSOrders);

-- =============================================
-- MONITOREO
-- =============================================

-- 23. Dashboard de sincronización
SELECT 
    'Última Sincronización' AS Métrica,
    'Productos' AS Entidad,
    ISNULL(CAST(MAX(LastSyncDate) AS NVARCHAR(50)), 'Nunca') AS Valor
FROM TOTVSProducts
UNION ALL
SELECT 'Última Sincronización', 'Clientes', ISNULL(CAST(MAX(LastSyncDate) AS NVARCHAR(50)), 'Nunca')
FROM TOTVSCustomers
UNION ALL
SELECT 'Última Sincronización', 'Pedidos', ISNULL(CAST(MAX(LastSyncDate) AS NVARCHAR(50)), 'Nunca')
FROM TOTVSOrders
UNION ALL
SELECT 'Total Registros', 'Productos', CAST(COUNT(*) AS NVARCHAR(50))
FROM TOTVSProducts
UNION ALL
SELECT 'Total Registros', 'Clientes', CAST(COUNT(*) AS NVARCHAR(50))
FROM TOTVSCustomers
UNION ALL
SELECT 'Total Registros', 'Pedidos', CAST(COUNT(*) AS NVARCHAR(50))
FROM TOTVSOrders;

GO
