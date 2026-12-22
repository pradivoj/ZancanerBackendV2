-- =============================================
-- TOTVS Customers Schema Update
-- =============================================
-- Script para actualizar la tabla TOTVSCustomers
-- con los campos correctos según la API real
-- =============================================

USE [LAFScrap]
GO

PRINT '?? Iniciando actualización de schema de TOTVSCustomers...'
GO

-- Verificar si la tabla existe
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSCustomers]') AND type in (N'U'))
BEGIN
    PRINT '?? Tabla TOTVSCustomers encontrada. Actualizando columnas...'

    -- Eliminar columnas que ya no se usan
    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSCustomers]') AND name = 'A1_BARRIO')
    BEGIN
        ALTER TABLE [dbo].[TOTVSCustomers] DROP COLUMN [A1_BARRIO];
        PRINT '  ? Columna A1_BARRIO eliminada (se reemplaza por A1_BAIRRO)';
    END

    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSCustomers]') AND name = 'A1_CONTACTO')
    BEGIN
        ALTER TABLE [dbo].[TOTVSCustomers] DROP COLUMN [A1_CONTACTO];
        PRINT '  ? Columna A1_CONTACTO eliminada (se reemplaza por A1_CONTATO)';
    END

    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSCustomers]') AND name = 'A1_PAISDES')
    BEGIN
        ALTER TABLE [dbo].[TOTVSCustomers] DROP COLUMN [A1_PAISDES];
        PRINT '  ? Columna A1_PAISDES eliminada';
    END

    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSCustomers]') AND name = 'A1_YLELGI')
    BEGIN
        ALTER TABLE [dbo].[TOTVSCustomers] DROP COLUMN [A1_YLELGI];
        PRINT '  ? Columna A1_YLELGI eliminada';
    END

    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSCustomers]') AND name = 'A1_YLEGA')
    BEGIN
        ALTER TABLE [dbo].[TOTVSCustomers] DROP COLUMN [A1_YLEGA];
        PRINT '  ? Columna A1_YLEGA eliminada';
    END

    -- Agregar nuevas columnas si no existen
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSCustomers]') AND name = 'A1_BAIRRO')
    BEGIN
        ALTER TABLE [dbo].[TOTVSCustomers] ADD [A1_BAIRRO] NVARCHAR(100) NULL;
        PRINT '  ? Columna A1_BAIRRO agregada';
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSCustomers]') AND name = 'A1_CONTATO')
    BEGIN
        ALTER TABLE [dbo].[TOTVSCustomers] ADD [A1_CONTATO] NVARCHAR(200) NULL;
        PRINT '  ? Columna A1_CONTATO agregada';
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSCustomers]') AND name = 'FECHA_ALTA_MODI')
    BEGIN
        ALTER TABLE [dbo].[TOTVSCustomers] ADD [FECHA_ALTA_MODI] NVARCHAR(20) NULL;
        PRINT '  ? Columna FECHA_ALTA_MODI agregada';
    END

    -- Cambiar tipo de datos de A1_XMOEDA si es NVARCHAR
    IF EXISTS (SELECT * FROM sys.columns 
               WHERE object_id = OBJECT_ID(N'[dbo].[TOTVSCustomers]') 
               AND name = 'A1_XMOEDA' 
               AND system_type_id = TYPE_ID('nvarchar'))
    BEGIN
        -- Crear columna temporal
        ALTER TABLE [dbo].[TOTVSCustomers] ADD [A1_XMOEDA_NEW] INT NULL;

        -- Copiar datos convertidos
        UPDATE [dbo].[TOTVSCustomers] 
        SET [A1_XMOEDA_NEW] = TRY_CAST([A1_XMOEDA] AS INT);

        -- Eliminar columna vieja
        ALTER TABLE [dbo].[TOTVSCustomers] DROP COLUMN [A1_XMOEDA];

        -- Renombrar columna nueva
        EXEC sp_rename 'TOTVSCustomers.A1_XMOEDA_NEW', 'A1_XMOEDA', 'COLUMN';

        PRINT '  ? Columna A1_XMOEDA convertida a INT';
    END

    PRINT '? Schema de TOTVSCustomers actualizado correctamente';
END
ELSE
BEGIN
    PRINT '??  Tabla TOTVSCustomers no existe. Ejecuta TOTVS_Complete_Setup.sql primero.';
END
GO

-- Recrear el stored procedure con los campos correctos
PRINT '?? Recreando stored procedure CSP_TOTVS_SYNC_CUSTOMERS...'
GO

IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[CSP_TOTVS_SYNC_CUSTOMERS]') AND type in (N'P', N'PC'))
    DROP PROCEDURE [dbo].[CSP_TOTVS_SYNC_CUSTOMERS]
GO

-- Limpiar procedimiento antiguo si existe
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[USP_TOTVS_SYNC_CUSTOMERS]') AND type in (N'P', N'PC'))
    DROP PROCEDURE [dbo].[USP_TOTVS_SYNC_CUSTOMERS]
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

PRINT '? Stored procedure CSP_TOTVS_SYNC_CUSTOMERS recreado correctamente'
GO

PRINT ''
PRINT '=========================================='
PRINT '? ACTUALIZACIÓN COMPLETADA'
PRINT '=========================================='
PRINT 'La tabla TOTVSCustomers ahora tiene los campos correctos:'
PRINT '  - A1_BAIRRO (en lugar de A1_BARRIO)'
PRINT '  - A1_CONTATO (en lugar de A1_CONTACTO)'
PRINT '  - FECHA_ALTA_MODI agregado'
PRINT '  - A1_XMOEDA como INT'
PRINT '  - Campos obsoletos eliminados'
PRINT ''
PRINT '?? Ahora puedes ejecutar la sincronización:'
PRINT '   POST /api/totvssync/sync-customers'
PRINT '=========================================='
GO
