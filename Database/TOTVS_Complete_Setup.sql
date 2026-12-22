-- =============================================
-- TOTVS Synchronization - Database Scripts
-- =============================================
-- Ejecutar en la base de datos: LAFScrap
-- =============================================

USE [LAFScrap]
GO

-- =============================================
-- 1. PRODUCTOS (Tabla B1 de TOTVS)
-- =============================================

-- Crear tabla de productos
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSProducts]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[TOTVSProducts] (
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [B1_COD] NVARCHAR(50) NOT NULL,
        [B1_CODCOCL] NVARCHAR(50),
        [B1_DESC] NVARCHAR(200),
        [B1_SEGUM] NVARCHAR(20),
        [B1_UM] NVARCHAR(20),
        [B1_XCILIND] NVARCHAR(50),
        [B1_XCODCLI] NVARCHAR(50),
        [B1_XETMP] NVARCHAR(50),
        [B1_XFAMILI] NVARCHAR(100),
        [B1_XGRAMMA] DECIMAL(18,2),
        [B1_XHEIGHT] DECIMAL(18,2),
        [B1_XOBSNPS] NVARCHAR(MAX),
        [B1_XOBSOLE] NVARCHAR(50),
        [B1_XREEMIT] NVARCHAR(50),
        [B1_XREFITE] NVARCHAR(50),
        [B1_XSCPSNP] NVARCHAR(50),
        [B1_XWIDTH] DECIMAL(18,2),
        [FECHA_LIB] NVARCHAR(20),
        [FECHA_REG] NVARCHAR(20),
        [LIB_APROB] NVARCHAR(50),
        [CreatedDate] DATETIME NOT NULL DEFAULT GETUTCDATE(),
        [LastSyncDate] DATETIME,
        [LastSyncCorrelationId] UNIQUEIDENTIFIER
    );

    CREATE UNIQUE INDEX IX_TOTVSProducts_B1_COD ON [dbo].[TOTVSProducts](B1_COD);
    CREATE INDEX IX_TOTVSProducts_LastSyncDate ON [dbo].[TOTVSProducts](LastSyncDate);

    PRINT '? Tabla TOTVSProducts creada exitosamente';
END
ELSE
BEGIN
    PRINT '??  Tabla TOTVSProducts ya existe';
END
GO

-- Stored Procedure para sincronizar productos
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[CSP_TOTVS_SYNC_PRODUCTS]') AND type in (N'P', N'PC'))
    DROP PROCEDURE [dbo].[CSP_TOTVS_SYNC_PRODUCTS]
GO

CREATE PROCEDURE [dbo].[CSP_TOTVS_SYNC_PRODUCTS]
    @B1_COD NVARCHAR(50),
    @B1_CODCOCL NVARCHAR(50),
    @B1_DESC NVARCHAR(200),
    @B1_SEGUM NVARCHAR(20),
    @B1_UM NVARCHAR(20),
    @B1_XCILIND NVARCHAR(50),
    @B1_XCODCLI NVARCHAR(50),
    @B1_XETMP NVARCHAR(50),
    @B1_XFAMILI NVARCHAR(100),
    @B1_XGRAMMA DECIMAL(18,2),
    @B1_XHEIGHT DECIMAL(18,2),
    @B1_XOBSNPS NVARCHAR(MAX),
    @B1_XOBSOLE NVARCHAR(50),
    @B1_XREEMIT NVARCHAR(50),
    @B1_XREFITE NVARCHAR(50),
    @B1_XSCPSNP NVARCHAR(50),
    @B1_XWIDTH DECIMAL(18,2),
    @FECHA_LIB NVARCHAR(20),
    @FECHA_REG NVARCHAR(20),
    @LIB_APROB NVARCHAR(50),
    @CorrelationId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;

    BEGIN TRY
        MERGE INTO TOTVSProducts AS Target
        USING (SELECT @B1_COD AS B1_COD) AS Source
        ON Target.B1_COD = Source.B1_COD
        WHEN MATCHED THEN
            UPDATE SET
                B1_CODCOCL = @B1_CODCOCL,
                B1_DESC = @B1_DESC,
                B1_SEGUM = @B1_SEGUM,
                B1_UM = @B1_UM,
                B1_XCILIND = @B1_XCILIND,
                B1_XCODCLI = @B1_XCODCLI,
                B1_XETMP = @B1_XETMP,
                B1_XFAMILI = @B1_XFAMILI,
                B1_XGRAMMA = @B1_XGRAMMA,
                B1_XHEIGHT = @B1_XHEIGHT,
                B1_XOBSNPS = @B1_XOBSNPS,
                B1_XOBSOLE = @B1_XOBSOLE,
                B1_XREEMIT = @B1_XREEMIT,
                B1_XREFITE = @B1_XREFITE,
                B1_XSCPSNP = @B1_XSCPSNP,
                B1_XWIDTH = @B1_XWIDTH,
                FECHA_LIB = @FECHA_LIB,
                FECHA_REG = @FECHA_REG,
                LIB_APROB = @LIB_APROB,
                LastSyncDate = GETUTCDATE(),
                LastSyncCorrelationId = @CorrelationId
        WHEN NOT MATCHED THEN
            INSERT (B1_COD, B1_CODCOCL, B1_DESC, B1_SEGUM, B1_UM, B1_XCILIND, B1_XCODCLI, 
                    B1_XETMP, B1_XFAMILI, B1_XGRAMMA, B1_XHEIGHT, B1_XOBSNPS, B1_XOBSOLE,
                    B1_XREEMIT, B1_XREFITE, B1_XSCPSNP, B1_XWIDTH, FECHA_LIB, FECHA_REG, LIB_APROB,
                    LastSyncDate, LastSyncCorrelationId, CreatedDate)
            VALUES (@B1_COD, @B1_CODCOCL, @B1_DESC, @B1_SEGUM, @B1_UM, @B1_XCILIND, @B1_XCODCLI,
                    @B1_XETMP, @B1_XFAMILI, @B1_XGRAMMA, @B1_XHEIGHT, @B1_XOBSNPS, @B1_XOBSOLE,
                    @B1_XREEMIT, @B1_XREFITE, @B1_XSCPSNP, @B1_XWIDTH, @FECHA_LIB, @FECHA_REG, @LIB_APROB,
                    GETUTCDATE(), @CorrelationId, GETUTCDATE());
    END TRY
    BEGIN CATCH
        DECLARE @ErrorMessage NVARCHAR(4000) = ERROR_MESSAGE();
        DECLARE @ErrorSeverity INT = ERROR_SEVERITY();
        DECLARE @ErrorState INT = ERROR_STATE();

        RAISERROR(@ErrorMessage, @ErrorSeverity, @ErrorState);
    END CATCH
END
GO

PRINT '? SP CSP_TOTVS_SYNC_PRODUCTS creado exitosamente';
GO

-- =============================================
-- 2. CLIENTES (Tabla A1 de TOTVS)
-- =============================================

-- Crear tabla de clientes
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSCustomers]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[TOTVSCustomers] (
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [A1_BAIRRO] NVARCHAR(100),
        [A1_CEP] NVARCHAR(20),
        [A1_CGC] NVARCHAR(50),
        [A1_COD] NVARCHAR(50) NOT NULL,
        [A1_CONTATO] NVARCHAR(200),
        [A1_EMAIL] NVARCHAR(200),
        [A1_END] NVARCHAR(500),
        [A1_EST] NVARCHAR(50),
        [A1_LOJA] NVARCHAR(50) NOT NULL,
        [A1_MUN] NVARCHAR(100),
        [A1_NOME] NVARCHAR(200),
        [A1_NREDUZ] NVARCHAR(200),
        [A1_PAIS] NVARCHAR(10),
        [A1_TEL] NVARCHAR(50),
        [A1_VEND] NVARCHAR(50),
        [A1_XCODMET] NVARCHAR(50),
        [A1_XMOEDA] INT,
        [FECHA_ALTA_MODI] NVARCHAR(20),
        [CreatedDate] DATETIME NOT NULL DEFAULT GETUTCDATE(),
        [LastSyncDate] DATETIME,
        [LastSyncCorrelationId] UNIQUEIDENTIFIER
    );

    CREATE UNIQUE INDEX IX_TOTVSCustomers_Code ON [dbo].[TOTVSCustomers](A1_COD, A1_LOJA);
    CREATE INDEX IX_TOTVSCustomers_LastSyncDate ON [dbo].[TOTVSCustomers](LastSyncDate);

    PRINT '? Tabla TOTVSCustomers creada exitosamente';
END
ELSE
BEGIN
    PRINT '??  Tabla TOTVSCustomers ya existe';
END
GO

-- Stored Procedure para sincronizar clientes
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[CSP_TOTVS_SYNC_CUSTOMERS]') AND type in (N'P', N'PC'))
    DROP PROCEDURE [dbo].[CSP_TOTVS_SYNC_CUSTOMERS]
GO

CREATE PROCEDURE [dbo].[CSP_TOTVS_SYNC_CUSTOMERS]
    @A1_BAIRRO NVARCHAR(100),
    @A1_CEP NVARCHAR(20),
    @A1_CGC NVARCHAR(50),
    @A1_COD NVARCHAR(50),
    @A1_CONTATO NVARCHAR(200),
    @A1_EMAIL NVARCHAR(200),
    @A1_END NVARCHAR(500),
    @A1_EST NVARCHAR(50),
    @A1_LOJA NVARCHAR(50),
    @A1_MUN NVARCHAR(100),
    @A1_NOME NVARCHAR(200),
    @A1_NREDUZ NVARCHAR(200),
    @A1_PAIS NVARCHAR(10),
    @A1_TEL NVARCHAR(50),
    @A1_VEND NVARCHAR(50),
    @A1_XCODMET NVARCHAR(50),
    @A1_XMOEDA INT,
    @FECHA_ALTA_MODI NVARCHAR(20),
    @CorrelationId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;

    BEGIN TRY
        MERGE INTO TOTVSCustomers AS Target
        USING (SELECT @A1_COD AS A1_COD, @A1_LOJA AS A1_LOJA) AS Source
        ON Target.A1_COD = Source.A1_COD AND Target.A1_LOJA = Source.A1_LOJA
        WHEN MATCHED THEN
            UPDATE SET
                A1_BAIRRO = @A1_BAIRRO,
                A1_CEP = @A1_CEP,
                A1_CGC = @A1_CGC,
                A1_CONTATO = @A1_CONTATO,
                A1_EMAIL = @A1_EMAIL,
                A1_END = @A1_END,
                A1_EST = @A1_EST,
                A1_MUN = @A1_MUN,
                A1_NOME = @A1_NOME,
                A1_NREDUZ = @A1_NREDUZ,
                A1_PAIS = @A1_PAIS,
                A1_TEL = @A1_TEL,
                A1_VEND = @A1_VEND,
                A1_XCODMET = @A1_XCODMET,
                A1_XMOEDA = @A1_XMOEDA,
                FECHA_ALTA_MODI = @FECHA_ALTA_MODI,
                LastSyncDate = GETUTCDATE(),
                LastSyncCorrelationId = @CorrelationId
        WHEN NOT MATCHED THEN
            INSERT (A1_BAIRRO, A1_CEP, A1_CGC, A1_COD, A1_CONTATO, A1_EMAIL, A1_END, A1_EST,
                    A1_LOJA, A1_MUN, A1_NOME, A1_NREDUZ, A1_PAIS, A1_TEL, A1_VEND,
                    A1_XCODMET, A1_XMOEDA, FECHA_ALTA_MODI,
                    LastSyncDate, LastSyncCorrelationId, CreatedDate)
            VALUES (@A1_BAIRRO, @A1_CEP, @A1_CGC, @A1_COD, @A1_CONTATO, @A1_EMAIL, @A1_END, @A1_EST,
                    @A1_LOJA, @A1_MUN, @A1_NOME, @A1_NREDUZ, @A1_PAIS, @A1_TEL, @A1_VEND,
                    @A1_XCODMET, @A1_XMOEDA, @FECHA_ALTA_MODI,
                    GETUTCDATE(), @CorrelationId, GETUTCDATE());
    END TRY
    BEGIN CATCH
        DECLARE @ErrorMessage NVARCHAR(4000) = ERROR_MESSAGE();
        DECLARE @ErrorSeverity INT = ERROR_SEVERITY();
        DECLARE @ErrorState INT = ERROR_STATE();

        RAISERROR(@ErrorMessage, @ErrorSeverity, @ErrorState);
    END CATCH
END
GO

PRINT '? SP CSP_TOTVS_SYNC_CUSTOMERS creado exitosamente';
GO

-- =============================================
-- 3. PEDIDOS (Tablas C5/C6 de TOTVS)
-- =============================================

-- Crear tabla de cabecera de pedidos (C5)
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSOrders]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[TOTVSOrders] (
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [C5_CLIENT] NVARCHAR(50),
        [C5_CLIENTE] NVARCHAR(50),
        [C5_CONDPAG] NVARCHAR(50),
        [C5_EMISSAO] NVARCHAR(20),
        [C5_FECENT] NVARCHAR(20),
        [C5_LOJACLI] NVARCHAR(50),
        [C5_LOJAENT] NVARCHAR(50),
        [C5_NUM] NVARCHAR(50) NOT NULL,
        [C5_PAISENT] NVARCHAR(10),
        [C5_TABELA] NVARCHAR(50),
        [C5_TRANSP] NVARCHAR(50),
        [C5_TXMOEDA] DECIMAL(18,2),
        [C5_VEND1] NVARCHAR(50),
        [C5_XBRRENT] NVARCHAR(100),
        [C5_XCPENTR] NVARCHAR(20),
        [C5_XDIRENT] NVARCHAR(500),
        [C5_XFECHOC] NVARCHAR(20),
        [C5_XMUNENT] NVARCHAR(100),
        [C5_XNOME] NVARCHAR(200),
        [C5_XOCCLI] NVARCHAR(50),
        [MONEDA] NVARCHAR(100),
        [CreatedDate] DATETIME NOT NULL DEFAULT GETUTCDATE(),
        [LastSyncDate] DATETIME,
        [LastSyncCorrelationId] UNIQUEIDENTIFIER
    );

    CREATE UNIQUE INDEX IX_TOTVSOrders_C5_NUM ON [dbo].[TOTVSOrders](C5_NUM);
    CREATE INDEX IX_TOTVSOrders_Cliente ON [dbo].[TOTVSOrders](C5_CLIENTE, C5_LOJACLI);
    CREATE INDEX IX_TOTVSOrders_LastSyncDate ON [dbo].[TOTVSOrders](LastSyncDate);
    CREATE INDEX IX_TOTVSOrders_XOCCLI ON [dbo].[TOTVSOrders](C5_XOCCLI);

    PRINT '? Tabla TOTVSOrders creada exitosamente';
END
ELSE
BEGIN
    PRINT '??  Tabla TOTVSOrders ya existe';
END
GO

-- Crear tabla de ítems de pedidos (C6)
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSOrderItems]') AND type in (N'U'))
BEGIN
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
    PRINT '??  Tabla TOTVSOrderItems ya existe';
END
GO

-- Stored Procedure para sincronizar cabecera de pedidos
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
GO

-- Stored Procedure para sincronizar ítems de pedidos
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
GO

-- =============================================
-- Verificación Final
-- =============================================

PRINT '';
PRINT '========================================';
PRINT '? INSTALACIÓN COMPLETADA';
PRINT '========================================';
PRINT '';
PRINT 'Tablas creadas:';
PRINT '  • TOTVSProducts';
PRINT '  • TOTVSCustomers';
PRINT '  • TOTVSOrders (Cabecera C5)';
PRINT '  • TOTVSOrderItems (Detalle C6)';
PRINT '';
PRINT 'Stored Procedures creados:';
PRINT '  • CSP_TOTVS_SYNC_PRODUCTS';
PRINT '  • CSP_TOTVS_SYNC_CUSTOMERS';
PRINT '  • CSP_TOTVS_SYNC_ORDER_HEADER';
PRINT '  • CSP_TOTVS_SYNC_ORDER_ITEM';
PRINT '';
PRINT '?? Siguiente paso:';
PRINT '   Ejecutar sincronización desde la API';
PRINT '';
GO

-- Consultas de verificación
SELECT 'TOTVSProducts' AS Tabla, COUNT(*) AS Registros FROM TOTVSProducts
UNION ALL
SELECT 'TOTVSCustomers', COUNT(*) FROM TOTVSCustomers
UNION ALL
SELECT 'TOTVSOrders', COUNT(*) FROM TOTVSOrders
UNION ALL
SELECT 'TOTVSOrderItems', COUNT(*) FROM TOTVSOrderItems;
GO
