-- Azure test site only: Maintenance > Company Info shows "GENESIS1 ONE" instead of blank boxes and "The Company table is not in this database".
-- The desktop's dbo.Company table is not in the trimmed test database, so this creates it (the columns genisis.CompanyInfo_Get / _Save use,
-- sql/main/630_maintenance_company_info.sql) and adds the one company row. After that the screen's Update button can change it.
--
-- Run against the test site's main database (the local copy is HISDB_AZ):
--   sqlcmd -S <server> -d <database> -E -C -b -i sql/hosting/azure-test-company-info.sql
--
-- Safe to run again: it creates the table only when it is missing and adds the row only when the table is empty (a saved row is kept).
-- It refuses to run unless dbo.PAY holds the 25 test payors, so it can never touch the full database (HISDB has 185 payors).
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @payors int = (SELECT COUNT(*) FROM dbo.PAY);
IF @payors <> 25
BEGIN
    RAISERROR(N'Not the Azure test database: dbo.PAY has %d payors, the test database has 25. Nothing changed.', 16, 1, @payors);
    RETURN;
END

BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.Company', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Company (
        COMCode nvarchar(50) NOT NULL CONSTRAINT PK_Company PRIMARY KEY,
        COMName nvarchar(150) NULL,
        COMAddress nvarchar(200) NULL,
        COMPhone nvarchar(15) NULL,
        COMFax nvarchar(15) NULL,
        COMEmail nvarchar(150) NULL,
        COMHomepage nvarchar(150) NULL,
        COMCurrentYear int NULL,
        COMLastUpdateUser nvarchar(20) NULL,
        COMLastUpdateDate datetime NULL
    );
    PRINT N'dbo.Company created.';
END

IF NOT EXISTS (SELECT 1 FROM dbo.Company)
BEGIN
    INSERT dbo.Company (COMCode, COMName, COMAddress, COMPhone, COMFax, COMEmail, COMHomepage, COMCurrentYear, COMLastUpdateUser, COMLastUpdateDate)
    VALUES (N'G11', N'GENESIS1 ONE', NULL, NULL, NULL, NULL, NULL, YEAR(GETDATE()), N'SETUP', GETDATE());
    PRINT N'GENESIS1 ONE company row added.';
END
ELSE IF EXISTS (SELECT 1 FROM dbo.Company WHERE COMName = N'GenesisOneOne')
BEGIN
    -- The name an earlier version of this script used.
    UPDATE dbo.Company SET COMName = N'GENESIS1 ONE', COMLastUpdateUser = N'SETUP', COMLastUpdateDate = GETDATE() WHERE COMName = N'GenesisOneOne';
    PRINT N'Company name changed to GENESIS1 ONE.';
END
ELSE
    PRINT N'dbo.Company already has a row; kept as it is.';

COMMIT;
