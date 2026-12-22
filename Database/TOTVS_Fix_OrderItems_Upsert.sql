-- =============================================
-- Fix: TOTVSOrderItems se perdían al reprocesar un pedido en una fecha distinta
-- =============================================
-- Problema: CSP_TOTVS_SYNC_ORDER_HEADER borraba TODOS los items del pedido
-- (DELETE FROM TOTVSOrderItems WHERE OrderId = @OrderId) cada vez que se
-- reprocesaba el header. Como la sincronización se hace día por día, si un
-- mismo pedido (C5_NUM) aparece en más de una fecha consultada, el segundo
-- procesamiento borraba los items ya guardados y solo dejaba los que vinieron
-- en esa segunda llamada, perdiendo items previamente sincronizados.
--
-- Solución: eliminar el DELETE masivo del header SP y hacer UPSERT de los
-- items por (OrderId, LINEA) en el item SP, de forma que cada línea se
-- actualice o inserte individualmente sin afectar al resto.
-- =============================================

USE [LAFScrap]
GO

PRINT '========================================';
PRINT 'Aplicando fix: UPSERT de TOTVSOrderItems';
PRINT '========================================';

-- Asegurar que exista un índice único para soportar el UPSERT por (OrderId, LINEA)
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes 
    WHERE name = 'UX_TOTVSOrderItems_OrderId_LINEA' 
      AND object_id = OBJECT_ID(N'[dbo].[TOTVSOrderItems]')
)
BEGIN
    PRINT 'Creando índice único UX_TOTVSOrderItems_OrderId_LINEA...';
    CREATE UNIQUE INDEX UX_TOTVSOrderItems_OrderId_LINEA
        ON [dbo].[TOTVSOrderItems] (OrderId, LINEA)
        WHERE LINEA IS NOT NULL;
    PRINT '? Índice creado';
END
ELSE
BEGIN
    PRINT '?  Índice UX_TOTVSOrderItems_OrderId_LINEA ya existe';
END
GO

-- =============================================
-- Recrear CSP_TOTVS_SYNC_ORDER_HEADER sin el DELETE masivo de items
-- =============================================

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

            -- NOTA: ya NO se borran los items existentes aquí.
            -- El upsert de cada item se hace individualmente en
            -- CSP_TOTVS_SYNC_ORDER_ITEM para no perder líneas sincronizadas
            -- en fechas anteriores.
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

PRINT '? SP CSP_TOTVS_SYNC_ORDER_HEADER actualizado (sin DELETE masivo de items)';

-- =============================================
-- Recrear CSP_TOTVS_SYNC_ORDER_ITEM como UPSERT por (OrderId, LINEA)
-- =============================================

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
        IF @LINEA IS NOT NULL AND EXISTS (
            SELECT 1 FROM TOTVSOrderItems WHERE OrderId = @OrderId AND LINEA = @LINEA
        )
        BEGIN
            -- Ya existe la línea para este pedido: actualizar en lugar de duplicar/perder otras líneas
            UPDATE TOTVSOrderItems
            SET
                C5_NUM = @C5_NUM,
                C6_PRODUTO = @C6_PRODUTO,
                C6_DESCRI = @C6_DESCRI,
                C6_QTDVEN = @C6_QTDVEN,
                C6_UM = @C6_UM,
                C6_UNSVEN = @C6_UNSVEN,
                C6_VALOR = @C6_VALOR,
                C6_XCODCLI = @C6_XCODCLI,
                C6_ENTREG = @C6_ENTREG,
                C6_XFECLI = @C6_XFECLI,
                C6_XFEREEN = @C6_XFEREEN,
                NUM_ORD_PROD = @NUM_ORD_PROD,
                LastSyncCorrelationId = @CorrelationId
            WHERE OrderId = @OrderId AND LINEA = @LINEA;
        END
        ELSE
        BEGIN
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

PRINT '? SP CSP_TOTVS_SYNC_ORDER_ITEM actualizado (UPSERT por OrderId+LINEA)';
PRINT '';
PRINT '========================================';
PRINT '? FIX APLICADO CORRECTAMENTE';
PRINT '========================================';
GO
