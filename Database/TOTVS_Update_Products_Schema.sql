-- =============================================
-- TOTVS Products Schema Update
-- =============================================
-- Script para actualizar la tabla TOTVSProducts
-- con los campos correctos según la API real
-- =============================================

USE [LAFScrap]
GO

PRINT '?? Iniciando actualización de schema de TOTVSProducts...'
GO

-- Verificar si la tabla existe
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSProducts]') AND type in (N'U'))
BEGIN
    PRINT '?? Tabla TOTVSProducts encontrada. Actualizando columnas...'

    -- Eliminar columnas que ya no se usan
    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSProducts]') AND name = 'B1_YLELGI')
    BEGIN
        ALTER TABLE [dbo].[TOTVSProducts] DROP COLUMN [B1_YLELGI];
        PRINT '  ? Columna B1_YLELGI eliminada';
    END

    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSProducts]') AND name = 'B1_YLELGA')
    BEGIN
        ALTER TABLE [dbo].[TOTVSProducts] DROP COLUMN [B1_YLELGA];
        PRINT '  ? Columna B1_YLELGA eliminada';
    END

    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSProducts]') AND name = 'B1_REFITE')
    BEGIN
        ALTER TABLE [dbo].[TOTVSProducts] DROP COLUMN [B1_REFITE];
        PRINT '  ? Columna B1_REFITE eliminada';
    END

    -- Agregar nuevas columnas si no existen
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSProducts]') AND name = 'FECHA_LIB')
    BEGIN
        ALTER TABLE [dbo].[TOTVSProducts] ADD [FECHA_LIB] NVARCHAR(20) NULL;
        PRINT '  ? Columna FECHA_LIB agregada';
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSProducts]') AND name = 'FECHA_REG')
    BEGIN
        ALTER TABLE [dbo].[TOTVSProducts] ADD [FECHA_REG] NVARCHAR(20) NULL;
        PRINT '  ? Columna FECHA_REG agregada';
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSProducts]') AND name = 'LIB_APROB')
    BEGIN
        ALTER TABLE [dbo].[TOTVSProducts] ADD [LIB_APROB] NVARCHAR(50) NULL;
        PRINT '  ? Columna LIB_APROB agregada';
    END

    -- Cambiar tipo de datos de columnas numéricas si son NVARCHAR
    IF EXISTS (SELECT * FROM sys.columns 
               WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSProducts]') 
               AND name = 'B1_XGRAMMA' 
               AND system_type_id = TYPE_ID('nvarchar'))
    BEGIN
        -- Crear columna temporal
        ALTER TABLE [dbo].[TOTVSProducts] ADD [B1_XGRAMMA_NEW] DECIMAL(18,2) NULL;

        -- Copiar datos convertidos
        UPDATE [dbo].[TOTVSProducts] 
        SET [B1_XGRAMMA_NEW] = TRY_CAST([B1_XGRAMMA] AS DECIMAL(18,2));

        -- Eliminar columna vieja
        ALTER TABLE [dbo].[TOTVSProducts] DROP COLUMN [B1_XGRAMMA];

        -- Renombrar columna nueva
        EXEC sp_rename 'TOTVSProducts.B1_XGRAMMA_NEW', 'B1_XGRAMMA', 'COLUMN';

        PRINT '  ? Columna B1_XGRAMMA convertida a DECIMAL(18,2)';
    END

    IF EXISTS (SELECT * FROM sys.columns 
               WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSProducts]') 
               AND name = 'B1_XHEIGHT' 
               AND system_type_id = TYPE_ID('nvarchar'))
    BEGIN
        ALTER TABLE [dbo].[TOTVSProducts] ADD [B1_XHEIGHT_NEW] DECIMAL(18,2) NULL;
        UPDATE [dbo].[TOTVSProducts] SET [B1_XHEIGHT_NEW] = TRY_CAST([B1_XHEIGHT] AS DECIMAL(18,2));
        ALTER TABLE [dbo].[TOTVSProducts] DROP COLUMN [B1_XHEIGHT];
        EXEC sp_rename 'TOTVSProducts.B1_XHEIGHT_NEW', 'B1_XHEIGHT', 'COLUMN';
        PRINT '  ? Columna B1_XHEIGHT convertida a DECIMAL(18,2)';
    END

    IF EXISTS (SELECT * FROM sys.columns 
               WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSProducts]') 
               AND name = 'B1_XWIDTH' 
               AND system_type_id = TYPE_ID('nvarchar'))
    BEGIN
        ALTER TABLE [dbo].[TOTVSProducts] ADD [B1_XWIDTH_NEW] DECIMAL(18,2) NULL;
        UPDATE [dbo].[TOTVSProducts] SET [B1_XWIDTH_NEW] = TRY_CAST([B1_XWIDTH] AS DECIMAL(18,2));
        ALTER TABLE [dbo].[TOTVSProducts] DROP COLUMN [B1_XWIDTH];
        EXEC sp_rename 'TOTVSProducts.B1_XWIDTH_NEW', 'B1_XWIDTH', 'COLUMN';
        PRINT '  ? Columna B1_XWIDTH convertida a DECIMAL(18,2)';
    END

    PRINT '? Schema de TOTVSProducts actualizado correctamente';
END
ELSE
BEGIN
    PRINT '??  Tabla TOTVSProducts no existe. Ejecuta TOTVS_Complete_Setup.sql primero.';
END
GO

-- Recrear el stored procedure con los campos correctos
PRINT '?? Recreando stored procedure CSP_TOTVS_SYNC_PRODUCTS...'
GO

IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[CSP_TOTVS_SYNC_PRODUCTS]') AND type in (N'P', N'PC'))
    DROP PROCEDURE [dbo].[CSP_TOTVS_SYNC_PRODUCTS]
GO

-- Limpiar procedimiento antiguo si existe
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[USP_TOTVS_SYNC_PRODUCTS]') AND type in (N'P', N'PC'))
    DROP PROCEDURE [dbo].[USP_TOTVS_SYNC_PRODUCTS]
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

PRINT '? Stored procedure CSP_TOTVS_SYNC_PRODUCTS recreado correctamente'
GO

PRINT ''
PRINT '=========================================='
PRINT '? ACTUALIZACIÓN COMPLETADA'
PRINT '=========================================='
PRINT 'La tabla TOTVSProducts ahora tiene los campos correctos:'
PRINT '  - FECHA_LIB, FECHA_REG, LIB_APROB agregados'
PRINT '  - B1_XGRAMMA, B1_XHEIGHT, B1_XWIDTH como DECIMAL'
PRINT '  - Campos obsoletos eliminados'
PRINT ''
PRINT '?? Ahora puedes ejecutar la sincronización:'
PRINT '   POST /api/totvssync/sync-products'
PRINT '=========================================='
GO
