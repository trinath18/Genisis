-- Azure test site only: shows the 25 payors of the trimmed test database under made-up company names instead of the real insurers'.
-- Changes dbo.PAY.PAYCompanyName, which every screen shows for a payor (Case Tracking's Payor list, enquiries, reports).
--
-- Run against the test site's main database (the local copy is HISDB_AZ):
--   sqlcmd -S <server> -d <database> -E -C -b -i sql/hosting/azure-test-payor-names.sql
--
-- Safe to run again. It refuses to run unless dbo.PAY holds exactly the 25 test payors, so it can never rename the payors of the full
-- database (HISDB has 185). The real names are kept in genisis.PayRealNameBackup; the block at the end (commented out) puts them back.
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @names TABLE (PAYCode nvarchar(4) PRIMARY KEY, NewName nvarchar(200) NOT NULL);
INSERT INTO @names (PAYCode, NewName) VALUES
    (N'AC', N'AirCond Sdn Bhd'),
    (N'AH', N'Aik Hong Sdn Bhd'),
    (N'AN', N'Alaf Naik Sdn Bhd'),
    (N'AO', N'Alpha Omega Sdn Bhd'),
    (N'AQ', N'Aquarium Specialist Sdn Bhd'),
    (N'AR', N'Abid Rahman Bhd'),
    (N'AX', N'Air Xavier Corp'),
    (N'AY', N'Andy Yeoh Tax'),
    (N'BS', N'Boon Seng Metal'),
    (N'CT', N'Champion Team Oil'),
    (N'GL', N'General Line Shipping'),
    (N'GT', N'Golden Trend Bhd'),
    (N'IW', N'International Workers Union'),
    (N'LG', N'Lucky Green'),
    (N'MQ', N'Merry Quarry Sdn Bhd'),
    (N'PJ', N'Parallel Joy Institute'),
    (N'PN', N'Pendant North'),
    (N'RW', N'Rain Water Berhad'),
    (N'SE', N'South East Motors'),
    (N'SI', N'Southern Ink Packaging'),
    (N'ST', N'Strait Trading Brokers'),
    (N'TA', N'Tanah Merah Landscape'),
    (N'TK', N'Taj Kapoor Fabric'),
    (N'UB', N'Urban Development'),
    (N'WK', N'Winter Clothings');

DECLARE @payors int = (SELECT COUNT(*) FROM dbo.PAY);
DECLARE @matched int = (SELECT COUNT(*) FROM dbo.PAY p JOIN @names n ON n.PAYCode = RTRIM(p.PAYCode));
IF @payors <> 25 OR @matched <> 25
BEGIN
    RAISERROR(N'Not the Azure test database: dbo.PAY has %d payors, %d of them the 25 test codes. Nothing changed.', 16, 1, @payors, @matched);
    RETURN;
END

BEGIN TRANSACTION;

IF SCHEMA_ID(N'genisis') IS NULL EXEC (N'CREATE SCHEMA genisis');
IF OBJECT_ID(N'genisis.PayRealNameBackup', N'U') IS NULL
    CREATE TABLE genisis.PayRealNameBackup (PAYCode nvarchar(4) NOT NULL PRIMARY KEY, PAYCompanyName nvarchar(200) NULL, SavedAt datetime NOT NULL DEFAULT GETDATE());

-- Keep each real name once (a second run must not overwrite it with the made-up one).
INSERT INTO genisis.PayRealNameBackup (PAYCode, PAYCompanyName)
SELECT RTRIM(p.PAYCode), p.PAYCompanyName
FROM dbo.PAY p
JOIN @names n ON n.PAYCode = RTRIM(p.PAYCode)
WHERE NOT EXISTS (SELECT 1 FROM genisis.PayRealNameBackup b WHERE b.PAYCode = RTRIM(p.PAYCode));

UPDATE p SET PAYCompanyName = n.NewName
FROM dbo.PAY p
JOIN @names n ON n.PAYCode = RTRIM(p.PAYCode)
WHERE ISNULL(p.PAYCompanyName, N'') <> n.NewName;

PRINT CONCAT(@@ROWCOUNT, N' payor name(s) changed.');
COMMIT;

-- To put the real names back:
-- UPDATE p SET PAYCompanyName = b.PAYCompanyName FROM dbo.PAY p JOIN genisis.PayRealNameBackup b ON b.PAYCode = RTRIM(p.PAYCode);
