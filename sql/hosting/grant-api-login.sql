-- Least-privilege permissions for the SQL login the hosted API connects with (Railway, or any machine that cannot use Windows authentication).
-- The API only calls stored procedures, so the login needs EXECUTE on:
--   * every procedure of the genisis schema (the API's own procedures: sql/genisis-main.sql, sql/genisis-maintenance.sql)
--   * the older dbo procedures the desktop application owns and the API calls as they are (listed below; found by scanning the API source)
-- Direct reads/writes done inside those procedures and through the cross-database synonyms need db_datareader / db_datawriter on HISDB,
-- HISMaintenance, HISWorkSheet, HISPayment and HISDMArchive (grant them separately). Maintenance > Security writes USR and GRP in
-- HISMaintenance; Membership > Deletion and user deletes write the archive tables in HISDMArchive.
--
-- Run as a sysadmin, once per environment. Idempotent. Replace N'apiuser' (one DECLARE per database block) with the name of your login.
-- If the API starts calling another dbo procedure, add it here.

-- ===== HISDB
GO
USE HISDB;
GO
DECLARE @login sysname = N'apiuser', @q sysname, @s nvarchar(max) = N'';
SET @q = QUOTENAME(@login);
IF USER_ID(@login) IS NULL
BEGIN
    SET @s = N'CREATE USER ' + @q + N' FOR LOGIN ' + @q;
    EXEC (@s);
    SET @s = N'';
END
SET @s += N'GRANT EXECUTE ON SCHEMA::genisis TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertCASOthers TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertCASOthers2 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertCASOthers_2015 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertCASRemark TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertCASRemark2 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertCASRemark3 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertCASRep TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertDIAFinal TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertDIAFirst TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertUD TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateBalLmt TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateCAS TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateCAS1 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateCASOthers TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateCASOthers2 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateCASOthers_2015 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateCASRemark TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateCASRemark2 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateCASRemark3 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateCASRep TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateDIAFirst TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateHOS TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateUD TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjupdateDIAFinal TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertCAS2013 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertCAS32013 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertCASOthers TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertCASOthers2 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertCASRemark TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertCASRemark2 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertCASRemark3 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertCASRep TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertDIAFinal TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertDIAFirst TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertUD TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.SearchCas TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.SearchCasAdjustment TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.SearchCasHistory TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.SearchCasHistorySuppmgmt TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.SearchCasHistorymgmt TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.SearchMBMCas TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.SearchMBMCovPersonsProc TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.SearchWorksheet TO ' + @q + N';';
-- called through genisis synonyms or from inside genisis procedures (cross-database writes)
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Upload_MBM_HIS TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Upload_MBMCovPersonsNew TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Upload_MBMCovPersonsTwo TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Upload_MBMXref_HIS TO ' + @q + N';';
-- The encrypt triggers on MBM, MBMTwo and MBMCoveredPersons (trgICEncrypt, trgMbmContactEncrypt, trgCICEncrypt) open SQLSymmetricKey_256 with
-- SelfSignedCertificate. Without these two grants every update of a member fails with SQL error 15151 ("Cannot find the symmetric key ...") and is
-- rolled back: Membership Adjustment / Registration, and Case Adjustment's Update (which refreshes the member's balance limit).
IF EXISTS (SELECT 1 FROM sys.symmetric_keys WHERE name = N'SQLSymmetricKey_256')
    SET @s += N'GRANT VIEW DEFINITION ON SYMMETRIC KEY::SQLSymmetricKey_256 TO ' + @q + N';';
IF EXISTS (SELECT 1 FROM sys.certificates WHERE name = N'SelfSignedCertificate')
    SET @s += N'GRANT CONTROL ON CERTIFICATE::SelfSignedCertificate TO ' + @q + N';';
EXEC (@s);
GO

-- ===== HISMaintenance
GO
USE HISMaintenance;
GO
DECLARE @login sysname = N'apiuser', @q sysname, @s nvarchar(max) = N'';
SET @q = QUOTENAME(@login);
IF USER_ID(@login) IS NULL
BEGIN
    SET @s = N'CREATE USER ' + @q + N' FOR LOGIN ' + @q;
    EXEC (@s);
    SET @s = N'';
END
SET @s += N'GRANT EXECUTE ON SCHEMA::genisis TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertCASLG TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Sp_AndroidNotification TO ' + @q + N';';
-- called through genisis synonyms or from inside genisis procedures (cross-database writes)
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertCASLG_2011 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjInsertCASRef TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateCASLG TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_AdjUpdateCASRef TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertCASRef TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Case_RegInsertCASRef1 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.SearchPendingReason TO ' + @q + N';';
EXEC (@s);
GO

-- ===== HISWorkSheet
GO
USE HISWorkSheet;
GO
DECLARE @login sysname = N'apiuser', @q sysname, @s nvarchar(max) = N'';
SET @q = QUOTENAME(@login);
IF USER_ID(@login) IS NULL
BEGIN
    SET @s = N'CREATE USER ' + @q + N' FOR LOGIN ' + @q;
    EXEC (@s);
    SET @s = N'';
END
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.CaseEnquiryNotes TO ' + @q + N';';
-- Invoice Processing: the legacy parameterized procedures its save calls through the genisis.WS_* synonyms
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_ClaimInvoice_2013 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_ClaimInvoice_WODIR TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_ClaimInvoice_WOFolDate TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_ClaimInvoice_WO2013 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Update_ClaimInvoice2013 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Update_ClaimInvoice_WODIR2013 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Update_ClaimInvoice_WOFolDate2013 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Update_ClaimInvoice_WO2013 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_ClaimInvActual2010 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Update_ClaimInvActual2010 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_ClaimInvActualGST TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Update_ClaimInvActualGST TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_ClaimInvoiceActOthers_New_2019 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Update_ClaimInvoiceActOthers_New_2019 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_ClaimInvoiceNotCov08 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Update_ClaimInvoiceNotCov08 TO ' + @q + N';';
-- Worksheet Registration: the legacy parameterized procedures its save calls through the genisis.WS_Insert_WS_* synonyms
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_WS_Claim_2012 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_WS_ClaimOthers_Jul08 TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_WS_ClaimLimit TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_WS_ClaimActual TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_WS_ClaimActualGST TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_WS_ClaimApprove TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_WS_ClaimHOS TO ' + @q + N';';
SET @s += N'GRANT EXECUTE ON OBJECT::dbo.Insert_WS_ClaimMBM TO ' + @q + N';';
EXEC (@s);
GO

-- ===== CISDB (clinical database; optional: skipped when it does not exist)
-- Read-only: the API reaches it through the genisis.Cis_* synonyms (plan, annual limit, premium, MCO, visit limit and CIS case reads); nothing writes to it.
GO
IF DB_ID(N'CISDB') IS NOT NULL
BEGIN
    DECLARE @cisSql nvarchar(max) = N'USE CISDB;
DECLARE @login sysname = N''apiuser'', @q sysname, @s nvarchar(max) = N'''';
SET @q = QUOTENAME(@login);
IF USER_ID(@login) IS NULL
BEGIN
    SET @s = N''CREATE USER '' + @q + N'' FOR LOGIN '' + @q;
    EXEC (@s);
END
IF IS_ROLEMEMBER(N''db_datareader'', @login) = 0
BEGIN
    SET @s = N''ALTER ROLE db_datareader ADD MEMBER '' + @q;
    EXEC (@s);
END';
    EXEC (@cisSql);
END
GO

-- ===== UploadDb (Membership > Upload Bordx staging database; optional: skipped when it does not exist, see create-upload-db.sql)
-- Read and write: the TmpUpload_* procedures stage the members of an upload there and SaveUploadDate / DeleteTmpUploadDate read and clear them.
GO
IF DB_ID(N'UploadDb') IS NOT NULL
BEGIN
    DECLARE @uploadSql nvarchar(max) = N'USE UploadDb;
DECLARE @login sysname = N''apiuser'', @q sysname, @s nvarchar(max) = N'''';
SET @q = QUOTENAME(@login);
IF USER_ID(@login) IS NULL
BEGIN
    SET @s = N''CREATE USER '' + @q + N'' FOR LOGIN '' + @q;
    EXEC (@s);
END
IF IS_ROLEMEMBER(N''db_datareader'', @login) = 0
BEGIN
    SET @s = N''ALTER ROLE db_datareader ADD MEMBER '' + @q;
    EXEC (@s);
END
IF IS_ROLEMEMBER(N''db_datawriter'', @login) = 0
BEGIN
    SET @s = N''ALTER ROLE db_datawriter ADD MEMBER '' + @q;
    EXEC (@s);
END';
    EXEC (@uploadSql);
END
GO

-- ===== Archive database (Membership > Deletion; optional: skipped when it does not exist)
-- HISDMArchive on one server, HISDBArchive on another (the first that exists, as 000_setup.sql chooses). Read and write: Deletion archives the removed membership through the genisis.Arch_*
-- synonyms. A restore of the archive database replaces its users, so run this again after one.
-- Also after a restore: the clustered primary keys of MBMArchive and MBMCoveredPersonsArchive can arrive disabled (the backup carries them that way), which makes those tables unreadable;
-- rebuild them: ALTER INDEX PK_MBMArchive ON <archive>.dbo.MBMArchive REBUILD; ALTER INDEX PK_MBMCoveredPersonsArchive ON <archive>.dbo.MBMCoveredPersonsArchive REBUILD;
GO
DECLARE @archiveDb sysname = CASE WHEN DB_ID(N'HISDMArchive') IS NOT NULL THEN N'HISDMArchive' WHEN DB_ID(N'HISDBArchive') IS NOT NULL THEN N'HISDBArchive' END;
IF @archiveDb IS NOT NULL
BEGIN
    DECLARE @archiveSql nvarchar(max) = N'USE ' + QUOTENAME(@archiveDb) + N';
DECLARE @login sysname = N''apiuser'', @q sysname, @s nvarchar(max) = N'''';
SET @q = QUOTENAME(@login);
IF USER_ID(@login) IS NULL
BEGIN
    SET @s = N''CREATE USER '' + @q + N'' FOR LOGIN '' + @q;
    EXEC (@s);
END
IF IS_ROLEMEMBER(N''db_datareader'', @login) = 0
BEGIN
    SET @s = N''ALTER ROLE db_datareader ADD MEMBER '' + @q;
    EXEC (@s);
END
IF IS_ROLEMEMBER(N''db_datawriter'', @login) = 0
BEGIN
    SET @s = N''ALTER ROLE db_datawriter ADD MEMBER '' + @q;
    EXEC (@s);
END';
    EXEC (@archiveSql);
END
GO
