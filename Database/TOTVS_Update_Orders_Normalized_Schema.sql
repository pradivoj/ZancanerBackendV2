-- =============================================
-- TOTVS Orders - Migration to Normalized Schema
-- =============================================
-- Ejecutar en la base de datos: LAFScrap
-- IMPORTANTE: Este script migra de ItemsJson a tabla normalizada
-- =============================================

USE [LAFScrap]
GO

PRINT '========================================';
PRINT 'INICIANDO MIGRACIÓN DE PEDIDOS';
PRINT 'De ItemsJson a Tabla Normalizada';
PRINT '========================================';
PRINT '';

-- =============================================
-- 1. Crear tabla de ítems si no existe
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSOrderItems]') AND type in (N'U'))
BEGIN
    PRINT 'Creando tabla TOTVSOrderItems...';

    CREATE TABLE [dbo].[TOTVSOrderItems] (
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [OrderId] INT NOT NULL,
        [C5_NUM] NVARCHAR(50) NOT NULL,
        [LINEA] NVARCHAR(10),
        [C6_PRODUTO] NVARCHAR(50),
        [C6_DESCRI] NVARCHAR(200),
        [C6_QTDVEN] DECIMAL(18,2),
        [C6_UM] NVARCHAR(20),
        [C6_UNSVEN] DECIMAL(18,2),
        [C6_VALOR] DECIMAL(18,2),
        [C6_XCODCLI] NVARCHAR(50),
        [C6_ENTREG] NVARCHAR(20),
        [C6_XFECLI] NVARCHAR(20),
        [C6_XFEREEN] NVARCHAR(20),
        [NUM_ORD_PROD] NVARCHAR(50),
        [CreatedDate] DATETIME NOT NULL DEFAULT GETUTCDATE(),
        [LastSyncCorrelationId] UNIQUEIDENTIFIER,
        CONSTRAINT FK_TOTVSOrderItems_TOTVSOrders FOREIGN KEY (OrderId) REFERENCES TOTVSOrders(Id) ON DELETE CASCADE
    );

    CREATE INDEX IX_TOTVSOrderItems_OrderId ON [dbo].[TOTVSOrderItems](OrderId);
    CREATE INDEX IX_TOTVSOrderItems_C5_NUM ON [dbo].[TOTVSOrderItems](C5_NUM);
    CREATE INDEX IX_TOTVSOrderItems_C6_PRODUTO ON [dbo].[TOTVSOrderItems](C6_PRODUTO);

    PRINT '? Tabla TOTVSOrderItems creada exitosamente';
END
ELSE
BEGIN
    PRINT '?  Tabla TOTVSOrderItems ya existe';
END
GO

-- =============================================
-- 2. Migrar datos existentes de ItemsJson
-- =============================================

IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSOrders]') AND name = 'ItemsJson')
BEGIN
    PRINT '';
    PRINT 'Migrando datos de ItemsJson a TOTVSOrderItems...';

    -- Migrar items desde JSON a tabla normalizada
    INSERT INTO TOTVSOrderItems (
        OrderId, C5_NUM, LINEA, C6_PRODUTO, C6_DESCRI, C6_QTDVEN, C6_UM, C6_UNSVEN,
        C6_VALOR, C6_XCODCLI, C6_ENTREG, C6_XFECLI, C6_XFEREEN, NUM_ORD_PROD,
        LastSyncCorrelationId, CreatedDate
    )
    SELECT
        o.Id,
        o.C5_NUM,
        j.LINEA,
        j.C6_PRODUTO,
        j.C6_DESCRI,
        TRY_CAST(j.C6_QTDVEN AS DECIMAL(18,2)),
        j.C6_UM,
        TRY_CAST(j.C6_UNSVEN AS DECIMAL(18,2)),
        TRY_CAST(j.C6_VALOR AS DECIMAL(18,2)),
        j.C6_XCODCLI,
        j.C6_ENTREG,
        j.C6_XFECLI,
        j.C6_XFEREEN,
        j.NUM_ORD_PROD,
        o.LastSyncCorrelationId,
        GETUTCDATE()
    FROM TOTVSOrders o
    CROSS APPLY OPENJSON(o.ItemsJson)
    WITH (
        LINEA NVARCHAR(10) '$.LINEA',
        C6_PRODUTO NVARCHAR(50) '$.C6_PRODUTO',
        C6_DESCRI NVARCHAR(200) '$.C6_DESCRI',
        C6_QTDVEN NVARCHAR(50) '$.C6_QTDVEN',
        C6_UM NVARCHAR(20) '$.C6_UM',
        C6_UNSVEN NVARCHAR(50) '$.C6_UNSVEN',
        C6_VALOR NVARCHAR(50) '$.C6_VALOR',
        C6_XCODCLI NVARCHAR(50) '$.C6_XCODCLI',
        C6_ENTREG NVARCHAR(20) '$.C6_ENTREG',
        C6_XFECLI NVARCHAR(20) '$.C6_XFECLI',
        C6_XFEREEN NVARCHAR(20) '$.C6_XFEREEN',
        NUM_ORD_PROD NVARCHAR(50) '$.NUM_ORD_PROD'
    ) AS j
    WHERE o.ItemsJson IS NOT NULL;

    DECLARE @MigratedItems INT = @@ROWCOUNT;
    PRINT '? ' + CAST(@MigratedItems AS NVARCHAR(10)) + ' ítems migrados exitosamente';

    -- Eliminar columna ItemsJson
    PRINT 'Eliminando columna ItemsJson...';
    ALTER TABLE TOTVSOrders DROP COLUMN ItemsJson;
    PRINT '? Columna ItemsJson eliminada';
END
ELSE
BEGIN
    PRINT '?  Columna ItemsJson no existe (esquema ya normalizado)';
END
GO

-- =============================================
-- 3. Actualizar Stored Procedures
-- =============================================

PRINT '';
PRINT 'Actualizando Stored Procedures...';

-- Drop old procedure if exists
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[USP_TOTVS_SYNC_ORDERS]') AND type in (N'P', N'PC'))
BEGIN
    DROP PROCEDURE [dbo].[USP_TOTVS_SYNC_ORDERS];
    PRINT '? USP_TOTVS_SYNC_ORDERS eliminado (procedimiento antiguo)';
END
GO

-- Create header sync procedure
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[CSP_TOTVS_SYNC_ORDER_HEADER]') AND type in (N'P', N'PC'))
    DROP PROCEDURE [dbo].[CSP_TOTVS_SYNC_ORDER_HEADER]
GO

CREATE PROCEDURE [dbo].[CSP_TOTVS_SYNC_ORDER_HEADER]
    @C5_CLIENT NVARCHAR(50),
    @C5_CLIENTE NVARCHAR(50),
    @C5_CONDPAG NVARCHAR(50),
    @C5_EMISSAO NVARCHAR(20),
    @C5_FECENT NVARCHAR(20),
    @C5_LOJACLI NVARCHAR(50),
    @C5_LOJAENT NVARCHAR(50),
    @C5_NUM NVARCHAR(50),
    @C5_PAISENT NVARCHAR(10),
    @C5_TABELA NVARCHAR(50),
    @C5_TRANSP NVARCHAR(50),
    @C5_TXMOEDA DECIMAL(18,2),
    @C5_VEND1 NVARCHAR(50),
    @C5_XBRRENT NVARCHAR(100),
    @C5_XCPENTR NVARCHAR(20),
    @C5_XDIRENT NVARCHAR(500),
    @C5_XFECHOC NVARCHAR(20),
    @C5_XMUNENT NVARCHAR(100),
    @C5_XNOME NVARCHAR(200),
    @C5_XOCCLI NVARCHAR(50),
    @MONEDA NVARCHAR(100),
    @CorrelationId UNIQUEIDENTIFIER,
    @OrderId INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    BEGIN TRY
        -- Verificar si el pedido ya existe
        SELECT @OrderId = Id 
        FROM TOTVSOrders 
        WHERE C5_NUM = @C5_NUM;

        IF @OrderId IS NOT NULL
        BEGIN
            -- Actualizar pedido existente
            UPDATE TOTVSOrders
            SET
                C5_CLIENT = @C5_CLIENT,
                C5_CLIENTE = @C5_CLIENTE,
                C5_CONDPAG = @C5_CONDPAG,
                C5_EMISSAO = @C5_EMISSAO,
                C5_FECENT = @C5_FECENT,
                C5_LOJACLI = @C5_LOJACLI,
                C5_LOJAENT = @C5_LOJAENT,
                C5_PAISENT = @C5_PAISENT,
                C5_TABELA = @C5_TABELA,
                C5_TRANSP = @C5_TRANSP,
                C5_TXMOEDA = @C5_TXMOEDA,
                C5_VEND1 = @C5_VEND1,
                C5_XBRRENT = @C5_XBRRENT,
                C5_XCPENTR = @C5_XCPENTR,
                C5_XDIRENT = @C5_XDIRENT,
                C5_XFECHOC = @C5_XFECHOC,
                C5_XMUNENT = @C5_XMUNENT,
                C5_XNOME = @C5_XNOME,
                C5_XOCCLI = @C5_XOCCLI,
                MONEDA = @MONEDA,
                LastSyncDate = GETUTCDATE(),
                LastSyncCorrelationId = @CorrelationId
            WHERE Id = @OrderId;

            -- Eliminar ítems existentes para reemplazarlos
            DELETE FROM TOTVSOrderItems WHERE OrderId = @OrderId;
        END
        ELSE
        BEGIN
            -- Insertar nuevo pedido
            INSERT INTO TOTVSOrders (
                C5_CLIENT, C5_CLIENTE, C5_CONDPAG, C5_EMISSAO, C5_FECENT, C5_LOJACLI, C5_LOJAENT,
                C5_NUM, C5_PAISENT, C5_TABELA, C5_TRANSP, C5_TXMOEDA, C5_VEND1, C5_XBRRENT,
                C5_XCPENTR, C5_XDIRENT, C5_XFECHOC, C5_XMUNENT, C5_XNOME, C5_XOCCLI, MONEDA,
                LastSyncDate, LastSyncCorrelationId, CreatedDate
            )
            VALUES (
                @C5_CLIENT, @C5_CLIENTE, @C5_CONDPAG, @C5_EMISSAO, @C5_FECENT, @C5_LOJACLI, @C5_LOJAENT,
                @C5_NUM, @C5_PAISENT, @C5_TABELA, @C5_TRANSP, @C5_TXMOEDA, @C5_VEND1, @C5_XBRRENT,
                @C5_XCPENTR, @C5_XDIRENT, @C5_XFECHOC, @C5_XMUNENT, @C5_XNOME, @C5_XOCCLI, @MONEDA,
                GETUTCDATE(), @CorrelationId, GETUTCDATE()
            );

            SET @OrderId = SCOPE_IDENTITY();
        END
    END TRY
    BEGIN CATCH
        DECLARE @ErrorMessage NVARCHAR(4000) = ERROR_MESSAGE();
        DECLARE @ErrorSeverity INT = ERROR_SEVERITY();
        DECLARE @ErrorState INT = ERROR_STATE();

        RAISERROR(@ErrorMessage, @ErrorSeverity, @ErrorState);
    END CATCH
END
GO

PRINT '? SP CSP_TOTVS_SYNC_ORDER_HEADER creado exitosamente';

-- Create item sync procedure
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[CSP_TOTVS_SYNC_ORDER_ITEM]') AND type in (N'P', N'PC'))
    DROP PROCEDURE [dbo].[CSP_TOTVS_SYNC_ORDER_ITEM]
GO

CREATE PROCEDURE [dbo].[CSP_TOTVS_SYNC_ORDER_ITEM]
    @OrderId INT,
    @C5_NUM NVARCHAR(50),
    @LINEA NVARCHAR(10),
    @C6_PRODUTO NVARCHAR(50),
    @C6_DESCRI NVARCHAR(200),
    @C6_QTDVEN DECIMAL(18,2),
    @C6_UM NVARCHAR(20),
    @C6_UNSVEN DECIMAL(18,2),
    @C6_VALOR DECIMAL(18,2),
    @C6_XCODCLI NVARCHAR(50),
    @C6_ENTREG NVARCHAR(20),
    @C6_XFECLI NVARCHAR(20),
    @C6_XFEREEN NVARCHAR(20),
    @NUM_ORD_PROD NVARCHAR(50),
    @CorrelationId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;

    BEGIN TRY
        INSERT INTO TOTVSOrderItems (
            OrderId, C5_NUM, LINEA, C6_PRODUTO, C6_DESCRI, C6_QTDVEN, C6_UM, C6_UNSVEN,
            C6_VALOR, C6_XCODCLI, C6_ENTREG, C6_XFECLI, C6_XFEREEN, NUM_ORD_PROD,
            LastSyncCorrelationId, CreatedDate
        )
        VALUES (
            @OrderId, @C5_NUM, @LINEA, @C6_PRODUTO, @C6_DESCRI, @C6_QTDVEN, @C6_UM, @C6_UNSVEN,
            @C6_VALOR, @C6_XCODCLI, @C6_ENTREG, @C6_XFECLI, @C6_XFEREEN, @NUM_ORD_PROD,
            @CorrelationId, GETUTCDATE()
        );
    END TRY
    BEGIN CATCH
        DECLARE @ErrorMessage NVARCHAR(4000) = ERROR_MESSAGE();
        DECLARE @ErrorSeverity INT = ERROR_SEVERITY();
        DECLARE @ErrorState INT = ERROR_STATE();

        RAISERROR(@ErrorMessage, @ErrorSeverity, @ErrorState);
    END CATCH
END
GO

PRINT '? SP CSP_TOTVS_SYNC_ORDER_ITEM creado exitosamente';

-- =============================================
-- 4. Verificación Final
-- =============================================

PRINT '';
PRINT '========================================';
PRINT '? MIGRACIÓN COMPLETADA';
PRINT '========================================';
PRINT '';
PRINT 'Estado actual:';

SELECT 
    'TOTVSOrders' AS Tabla, 
    COUNT(*) AS Registros 
FROM TOTVSOrders
UNION ALL
SELECT 
    'TOTVSOrderItems', 
    COUNT(*) 
FROM TOTVSOrderItems;

PRINT '';
PRINT 'Stored Procedures disponibles:';
PRINT '  • CSP_TOTVS_SYNC_ORDER_HEADER';
PRINT '  • CSP_TOTVS_SYNC_ORDER_ITEM';
PRINT '';
PRINT '??  IMPORTANTE:';
PRINT '   El servicio .NET ya está configurado para usar el esquema normalizado.';
PRINT '   Ahora puedes ejecutar la sincronización desde la API.';
PRINT '';
GO
