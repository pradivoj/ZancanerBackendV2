-- =============================================
-- Consultas de Verificación - TOTVS Orders
-- =============================================

USE [LAFScrap]
GO

-- 1. Ver estructura de tablas
PRINT '========================================';
PRINT '1. ESTRUCTURA DE TABLAS';
PRINT '========================================';
EXEC sp_help 'TOTVSOrders';
EXEC sp_help 'TOTVSOrderItems';
GO

-- 2. Conteo general
PRINT '';
PRINT '========================================';
PRINT '2. CONTEO DE REGISTROS';
PRINT '========================================';
SELECT 
    'TOTVSOrders' AS Tabla, 
    COUNT(*) AS Total,
    COUNT(DISTINCT C5_NUM) AS PedidosUnicos
FROM TOTVSOrders
UNION ALL
SELECT 
    'TOTVSOrderItems', 
    COUNT(*),
    COUNT(DISTINCT C5_NUM)
FROM TOTVSOrderItems;
GO

-- 3. Ver pedidos recientes
PRINT '';
PRINT '========================================';
PRINT '3. PEDIDOS MÁS RECIENTES';
PRINT '========================================';
SELECT TOP 10
    Id,
    C5_NUM,
    C5_CLIENTE,
    C5_XNOME,
    C5_EMISSAO,
    MONEDA,
    CreatedDate,
    LastSyncDate
FROM TOTVSOrders
ORDER BY LastSyncDate DESC;
GO

-- 4. Ver pedidos con cantidad de ítems
PRINT '';
PRINT '========================================';
PRINT '4. PEDIDOS CON CANTIDAD DE ÍTEMS';
PRINT '========================================';
SELECT 
    o.C5_NUM AS NumeroPedido,
    o.C5_XNOME AS Cliente,
    o.C5_EMISSAO AS FechaEmision,
    o.MONEDA,
    COUNT(i.Id) AS CantidadItems,
    SUM(i.C6_VALOR) AS ValorTotal,
    o.LastSyncDate AS UltimaSync
FROM TOTVSOrders o
LEFT JOIN TOTVSOrderItems i ON o.Id = i.OrderId
GROUP BY o.C5_NUM, o.C5_XNOME, o.C5_EMISSAO, o.MONEDA, o.LastSyncDate
ORDER BY o.LastSyncDate DESC;
GO

-- 5. Ver detalle completo de un pedido
PRINT '';
PRINT '========================================';
PRINT '5. DETALLE COMPLETO DE UN PEDIDO';
PRINT '========================================';
-- Cambia '000585' por el número de pedido que quieras ver
DECLARE @PedidoNum NVARCHAR(50) = (SELECT TOP 1 C5_NUM FROM TOTVSOrders ORDER BY LastSyncDate DESC);

PRINT 'Mostrando pedido: ' + @PedidoNum;

-- Cabecera
SELECT 
    'CABECERA' AS Seccion,
    o.*
FROM TOTVSOrders o
WHERE C5_NUM = @PedidoNum;

-- Ítems
SELECT 
    'ITEMS' AS Seccion,
    i.*
FROM TOTVSOrderItems i
WHERE C5_NUM = @PedidoNum
ORDER BY LINEA;
GO

-- 6. Productos más pedidos
PRINT '';
PRINT '========================================';
PRINT '6. PRODUCTOS MÁS PEDIDOS';
PRINT '========================================';
SELECT TOP 10
    C6_PRODUTO AS Producto,
    C6_DESCRI AS Descripcion,
    COUNT(*) AS VecesOrdenado,
    SUM(C6_QTDVEN) AS CantidadTotal,
    SUM(C6_VALOR) AS ValorTotal
FROM TOTVSOrderItems
GROUP BY C6_PRODUTO, C6_DESCRI
ORDER BY COUNT(*) DESC;
GO

-- 7. Verificar integridad relacional
PRINT '';
PRINT '========================================';
PRINT '7. VERIFICACIÓN DE INTEGRIDAD';
PRINT '========================================';

-- Ítems sin pedido (no debería haber ninguno)
SELECT 
    'Items huérfanos' AS Verificacion,
    COUNT(*) AS Cantidad
FROM TOTVSOrderItems i
WHERE NOT EXISTS (
    SELECT 1 FROM TOTVSOrders o WHERE o.Id = i.OrderId
);

-- Pedidos sin ítems (puede ser normal)
SELECT 
    'Pedidos sin items' AS Verificacion,
    COUNT(*) AS Cantidad
FROM TOTVSOrders o
WHERE NOT EXISTS (
    SELECT 1 FROM TOTVSOrderItems i WHERE i.OrderId = o.Id
);
GO

-- 8. Ver historial de sincronizaciones
PRINT '';
PRINT '========================================';
PRINT '8. HISTORIAL DE SINCRONIZACIONES';
PRINT '========================================';
SELECT 
    CAST(LastSyncDate AS DATE) AS Fecha,
    COUNT(*) AS PedidosSincronizados,
    COUNT(DISTINCT LastSyncCorrelationId) AS SesionesSync
FROM TOTVSOrders
WHERE LastSyncDate IS NOT NULL
GROUP BY CAST(LastSyncDate AS DATE)
ORDER BY Fecha DESC;
GO

PRINT '';
PRINT '========================================';
PRINT 'VERIFICACIÓN COMPLETADA';
PRINT '========================================';
