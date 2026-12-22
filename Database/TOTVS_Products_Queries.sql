-- =============================================
-- TOTVS Products - Consultas de Verificación
-- =============================================
-- Queries útiles para inspeccionar productos sincronizados
-- =============================================

USE [LAFScrap]
GO

-- =============================================
-- 1. INSPECCIÓN BÁSICA
-- =============================================

-- Ver todos los productos sincronizados
SELECT 
    B1_COD AS Codigo,
    B1_DESC AS Descripcion,
    B1_UM AS Unidad,
    FECHA_REG AS FechaRegistro,
    LastSyncDate AS UltimaSync
FROM TOTVSProducts
ORDER BY LastSyncDate DESC;

-- Contar productos totales
SELECT 
    COUNT(*) AS TotalProductos,
    COUNT(DISTINCT B1_XFAMILI) AS TotalFamilias,
    COUNT(CASE WHEN B1_XOBSOLE IS NOT NULL AND B1_XOBSOLE != '' THEN 1 END) AS Obsoletos
FROM TOTVSProducts;

-- Ver productos sincronizados hoy
SELECT 
    B1_COD,
    B1_DESC,
    B1_UM,
    LastSyncDate
FROM TOTVSProducts
WHERE CAST(LastSyncDate AS DATE) = CAST(GETUTCDATE() AS DATE)
ORDER BY LastSyncDate DESC;

-- =============================================
-- 2. ANÁLISIS DE CAMPOS NUMÉRICOS
-- =============================================

-- Productos con dimensiones
SELECT 
    B1_COD AS Codigo,
    B1_DESC AS Descripcion,
    B1_XGRAMMA AS Gramaje,
    B1_XHEIGHT AS Alto,
    B1_XWIDTH AS Ancho,
    B1_UM AS Unidad
FROM TOTVSProducts
WHERE B1_XGRAMMA > 0 OR B1_XHEIGHT > 0 OR B1_XWIDTH > 0
ORDER BY B1_XGRAMMA DESC;

-- Estadísticas de dimensiones
SELECT 
    AVG(B1_XGRAMMA) AS GramajePromedio,
    MIN(B1_XGRAMMA) AS GramajeMinimo,
    MAX(B1_XGRAMMA) AS GramajeMaximo,
    AVG(B1_XHEIGHT) AS AltoPromedio,
    AVG(B1_XWIDTH) AS AnchoPromedio
FROM TOTVSProducts
WHERE B1_XGRAMMA > 0;

-- =============================================
-- 3. ANÁLISIS POR FAMILIA
-- =============================================

-- Productos por familia
SELECT 
    B1_XFAMILI AS Familia,
    COUNT(*) AS CantidadProductos,
    MIN(FECHA_REG) AS FechaRegistroMasAntigua,
    MAX(FECHA_REG) AS FechaRegistroMasReciente
FROM TOTVSProducts
WHERE B1_XFAMILI IS NOT NULL AND B1_XFAMILI != ''
GROUP BY B1_XFAMILI
ORDER BY CantidadProductos DESC;

-- Productos de una familia específica
SELECT 
    B1_COD,
    B1_DESC,
    B1_UM,
    B1_XFAMILI
FROM TOTVSProducts
WHERE B1_XFAMILI = 'TU_FAMILIA_AQUI'  -- Reemplazar con el valor real
ORDER BY B1_DESC;

-- =============================================
-- 4. BÚSQUEDA Y FILTROS
-- =============================================

-- Buscar producto por código
SELECT *
FROM TOTVSProducts
WHERE B1_COD = '032545J';  -- Reemplazar con el código que necesites

-- Buscar productos por descripción (contiene texto)
SELECT 
    B1_COD,
    B1_DESC,
    B1_UM,
    FECHA_REG
FROM TOTVSProducts
WHERE B1_DESC LIKE '%LACA%'  -- Reemplazar con tu búsqueda
ORDER BY B1_DESC;

-- Productos con código de cliente específico
SELECT 
    B1_COD,
    B1_DESC,
    B1_XCODCLI AS CodigoCliente,
    B1_CODCOCL AS CodCliente2
FROM TOTVSProducts
WHERE B1_XCODCLI IS NOT NULL AND B1_XCODCLI != ''
   OR B1_CODCOCL IS NOT NULL AND B1_CODCOCL != ''
ORDER BY B1_XCODCLI;

-- =============================================
-- 5. PRODUCTOS CON CAMPOS ESPECIALES
-- =============================================

-- Productos con observaciones
SELECT 
    B1_COD,
    B1_DESC,
    B1_XOBSNPS AS Observaciones
FROM TOTVSProducts
WHERE B1_XOBSNPS IS NOT NULL AND B1_XOBSNPS != ''
ORDER BY LastSyncDate DESC;

-- Productos obsoletos
SELECT 
    B1_COD,
    B1_DESC,
    B1_XOBSOLE AS MarcaObsoleto
FROM TOTVSProducts
WHERE B1_XOBSOLE IS NOT NULL AND B1_XOBSOLE != ''
ORDER BY FECHA_REG DESC;

-- Productos con cilindro
SELECT 
    B1_COD,
    B1_DESC,
    B1_XCILIND AS Cilindro
FROM TOTVSProducts
WHERE B1_XCILIND IS NOT NULL AND B1_XCILIND != ''
ORDER BY B1_XCILIND;

-- Productos con reemplazo
SELECT 
    B1_COD,
    B1_DESC,
    B1_XREEMIT AS Reemplazo,
    B1_XREFITE AS Referencia
FROM TOTVSProducts
WHERE (B1_XREEMIT IS NOT NULL AND B1_XREEMIT != '')
   OR (B1_XREFITE IS NOT NULL AND B1_XREFITE != '')
ORDER BY B1_COD;

-- =============================================
-- 6. ANÁLISIS DE SINCRONIZACIÓN
-- =============================================

-- Últimos productos sincronizados (con todos los detalles)
SELECT TOP 20
    B1_COD,
    B1_DESC,
    B1_UM,
    B1_XGRAMMA,
    B1_XHEIGHT,
    B1_XWIDTH,
    FECHA_REG,
    FECHA_LIB,
    LIB_APROB,
    LastSyncDate,
    LastSyncCorrelationId
FROM TOTVSProducts
ORDER BY LastSyncDate DESC;

-- Productos sincronizados por correlation ID
SELECT 
    LastSyncCorrelationId,
    COUNT(*) AS CantidadProductos,
    MIN(LastSyncDate) AS InicioSync,
    MAX(LastSyncDate) AS FinSync
FROM TOTVSProducts
WHERE LastSyncCorrelationId IS NOT NULL
GROUP BY LastSyncCorrelationId
ORDER BY MIN(LastSyncDate) DESC;

-- Ver productos de una sincronización específica
DECLARE @CorrelationId UNIQUEIDENTIFIER = 'TU-GUID-AQUI'  -- Reemplazar con el GUID real

SELECT 
    B1_COD,
    B1_DESC,
    B1_UM,
    FECHA_REG,
    LastSyncDate
FROM TOTVSProducts
WHERE LastSyncCorrelationId = @CorrelationId
ORDER BY B1_COD;

-- =============================================
-- 7. CONTROL DE CALIDAD
-- =============================================

-- Productos con códigos duplicados (no debería haber)
SELECT 
    B1_COD,
    COUNT(*) AS Duplicados
FROM TOTVSProducts
GROUP BY B1_COD
HAVING COUNT(*) > 1;

-- Productos sin descripción
SELECT 
    B1_COD,
    B1_UM,
    FECHA_REG
FROM TOTVSProducts
WHERE B1_DESC IS NULL OR B1_DESC = ''
ORDER BY B1_COD;

-- Productos sin unidad de medida
SELECT 
    B1_COD,
    B1_DESC,
    FECHA_REG
FROM TOTVSProducts
WHERE B1_UM IS NULL OR B1_UM = ''
ORDER BY B1_COD;

-- =============================================
-- 8. EXPORTACIÓN Y REPORTING
-- =============================================

-- Vista completa para exportar a Excel
SELECT 
    B1_COD AS [Código],
    B1_CODCOCL AS [Código Cliente],
    B1_DESC AS [Descripción],
    B1_SEGUM AS [2da Unidad],
    B1_UM AS [Unidad],
    B1_XCILIND AS [Cilindro],
    B1_XCODCLI AS [Cod. Cliente Alt],
    B1_XETMP AS [ETMP],
    B1_XFAMILI AS [Familia],
    B1_XGRAMMA AS [Gramaje],
    B1_XHEIGHT AS [Alto],
    B1_XOBSNPS AS [Observaciones SNPS],
    B1_XOBSOLE AS [Obsoleto],
    B1_XREEMIT AS [Reemplazo],
    B1_XREFITE AS [Referencia],
    B1_XSCPSNP AS [Tipo Alta SNP],
    B1_XWIDTH AS [Ancho],
    FECHA_LIB AS [Fecha Liberación],
    FECHA_REG AS [Fecha Registro],
    LIB_APROB AS [Lib. Aprobada],
    CreatedDate AS [Fecha Creación Local],
    LastSyncDate AS [Última Sincronización]
FROM TOTVSProducts
ORDER BY LastSyncDate DESC;

-- Dashboard resumen
SELECT 
    'Total Productos' AS Metrica,
    CAST(COUNT(*) AS NVARCHAR(50)) AS Valor
FROM TOTVSProducts

UNION ALL

SELECT 
    'Sincronizados Hoy',
    CAST(COUNT(*) AS NVARCHAR(50))
FROM TOTVSProducts
WHERE CAST(LastSyncDate AS DATE) = CAST(GETUTCDATE() AS DATE)

UNION ALL

SELECT 
    'Con Dimensiones',
    CAST(COUNT(*) AS NVARCHAR(50))
FROM TOTVSProducts
WHERE B1_XGRAMMA > 0 OR B1_XHEIGHT > 0 OR B1_XWIDTH > 0

UNION ALL

SELECT 
    'Con Familia',
    CAST(COUNT(*) AS NVARCHAR(50))
FROM TOTVSProducts
WHERE B1_XFAMILI IS NOT NULL AND B1_XFAMILI != ''

UNION ALL

SELECT 
    'Obsoletos',
    CAST(COUNT(*) AS NVARCHAR(50))
FROM TOTVSProducts
WHERE B1_XOBSOLE IS NOT NULL AND B1_XOBSOLE != ''

UNION ALL

SELECT 
    'Última Sincronización',
    CONVERT(NVARCHAR(50), MAX(LastSyncDate), 120)
FROM TOTVSProducts;

-- =============================================
-- 9. LIMPIEZA Y MANTENIMIENTO
-- =============================================

-- Ver productos antiguos (más de 90 días sin sincronizar)
SELECT 
    B1_COD,
    B1_DESC,
    LastSyncDate,
    DATEDIFF(DAY, LastSyncDate, GETUTCDATE()) AS DiasDesdeSync
FROM TOTVSProducts
WHERE LastSyncDate < DATEADD(DAY, -90, GETUTCDATE())
ORDER BY LastSyncDate;

-- PRECAUCIÓN: Eliminar productos antiguos (descomentar para ejecutar)
/*
DELETE FROM TOTVSProducts
WHERE LastSyncDate < DATEADD(DAY, -180, GETUTCDATE());
*/

-- PRECAUCIÓN: Limpiar toda la tabla (descomentar para ejecutar)
/*
TRUNCATE TABLE TOTVSProducts;
*/

-- =============================================
-- 10. ÍNDICES Y PERFORMANCE
-- =============================================

-- Ver índices de la tabla
SELECT 
    i.name AS IndexName,
    i.type_desc AS IndexType,
    COL_NAME(ic.object_id, ic.column_id) AS ColumnName
FROM sys.indexes i
INNER JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
WHERE i.object_id = OBJECT_ID('TOTVSProducts')
ORDER BY i.name, ic.index_column_id;

-- Estadísticas de la tabla
EXEC sp_spaceused 'TOTVSProducts';

-- =============================================
-- FIN DE QUERIES
-- =============================================
