-- Rights of the member portal's own SQL login. The portal faces the internet, so it gets its own login that can run the memberportal procedures and
-- nothing else: not the staff procedures, and no table of the main database directly. Run as an administrator, after the other scripts of this folder.
--
-- First create the login yourself, with a password only you and the portal's settings know:
--     CREATE LOGIN memberportal WITH PASSWORD = '...';
-- Then check the names below and run this script in the main database. Safe to run again.
SET NOCOUNT ON;
DECLARE @Login sysname = N'memberportal';
DECLARE @MaintenanceDb sysname = N'HISMaintenance';
DECLARE @WorksheetDb sysname = N'HISWorkSheet';
DECLARE @PaymentDb sysname = N'HISPayment';

IF SCHEMA_ID(N'memberportal') IS NULL OR SUSER_ID(@Login) IS NULL
BEGIN
    RAISERROR(N'STOPPED: run this in the main database after the member portal scripts, and create the login "%s" first.', 16, 1, @Login);
    RETURN;
END

DECLARE @sql nvarchar(max) = N'', @q nvarchar(300) = QUOTENAME(@Login);
SET @sql = N'IF USER_ID(N''' + REPLACE(@Login, N'''', N'''''') + N''') IS NULL CREATE USER ' + @q + N' FOR LOGIN ' + @q + N';
GRANT EXECUTE ON SCHEMA::memberportal TO ' + @q + N';';
EXEC (@sql);

-- Me_Claims asks whether the payment synonyms exist; without this right the answer is always no and no claim would ever show as paid.
SET @sql = N'';
SELECT @sql += N'GRANT VIEW DEFINITION ON genisis.' + QUOTENAME(name) + N' TO ' + @q + N';' FROM sys.synonyms
WHERE schema_id = SCHEMA_ID(N'genisis') AND name IN (N'Pay_Payment2HOS', N'Pay_Payment2MBM');
EXEC (@sql);

-- Ownership chaining stops at the database's edge, so the procedures need SELECT on exactly the objects they read in the other databases.
SET @sql = N'';
SELECT @sql += N'
USE ' + QUOTENAME(d) + N';
IF USER_ID(N''' + REPLACE(@Login, N'''', N'''''') + N''') IS NULL CREATE USER ' + @q + N' FOR LOGIN ' + @q + N';
GRANT SELECT ON dbo.' + QUOTENAME(t) + N' TO ' + @q + N';'
FROM (VALUES (@MaintenanceDb, N'CASLG'), (@WorksheetDb, N'Claim'), (@WorksheetDb, N'ClaimActual'), (@WorksheetDb, N'ClaimApprove'),
             (@PaymentDb, N'Payment2HOS'), (@PaymentDb, N'Payment2MBM')) v (d, t)
WHERE DB_ID(d) IS NOT NULL AND OBJECT_ID(QUOTENAME(d) + N'.dbo.' + QUOTENAME(t)) IS NOT NULL;
EXEC (@sql);
PRINT N'Done.';
GO
