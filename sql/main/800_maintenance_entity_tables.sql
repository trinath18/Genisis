-- Maintenance > Entity (legacy frmMaintenanceGeneral, "Entity Maintenance"): the tabs other than Hospital Info (780_maintenance_hospitals.sql).
-- Payor Info (dbo.PAY), Payor Group (dbo.PAYGRP), Payor Branch (dbo.BRN), Service Provider (dbo.SRV), Access Fees (dbo.PRV), Hospital Group (dbo.HOSGrp),
-- Group Company (dbo.CompanyGRP, and CISDB GRPCompany), Clinic Info (dbo.CLN), Agent (dbo.Agent), Special Approval (maintenance SpecApprove) and
-- Invoice Rec. Mode (maintenance InvRecMode).
-- Every list returns the columns under the names the API gives the screen (dates dd/mm/yyyy, amounts as text). The API trims and upper-cases the values as
-- the desktop's ChkStr did, checks the mandatory fields in the desktop's order, and keeps the transaction.
-- Save results: 0 saved, 1 the record to change is not found, 2 the key is taken ("Record Duplicated!"). Delete results: 0 deleted, 1 not found,
-- 2 in use (Message says where, the desktop's text).

-- The drop-down lists of the tabs: Code and Name.
CREATE OR ALTER PROCEDURE genisis.EntityTables_Lookup
    @list varchar(30)
AS
BEGIN
    SET NOCOUNT ON;
    IF @list = 'health'
        SELECT RTRIM(HLTCode) AS Code, RTRIM(ISNULL(HLTDescription, N'')) AS Name FROM dbo.HLT ORDER BY HLTCode;
    ELSE IF @list = 'insured'
        SELECT RTRIM(INSCode) AS Code, RTRIM(ISNULL(INSDescription, N'')) AS Name FROM dbo.INS ORDER BY INSCode;
    ELSE IF @list = 'payorGroup'
        SELECT RTRIM(PAYGRPCode) AS Code, RTRIM(ISNULL(PAYGRPName, N'')) AS Name FROM dbo.PAYGRP ORDER BY PAYGRPCode;
    ELSE IF @list = 'payor'
        SELECT RTRIM(PAYCode) AS Code, RTRIM(ISNULL(PAYCompanyName, N'')) AS Name FROM dbo.PAY ORDER BY PAYCode;
    ELSE IF @list = 'city'
        SELECT RTRIM(CTYCode) AS Code, RTRIM(ISNULL(CTYDescription, N'')) AS Name FROM genisis.Maint_CTY ORDER BY CTYDescription;
    ELSE IF @list = 'cityName'
        SELECT DISTINCT RTRIM(CTYDescription) AS Code, RTRIM(CTYDescription) AS Name FROM genisis.Maint_CTY WHERE NULLIF(RTRIM(CTYDescription), N'') IS NOT NULL ORDER BY 1;
    ELSE IF @list = 'stateName'
        SELECT DISTINCT RTRIM(STADescription) AS Code, RTRIM(STADescription) AS Name FROM dbo.STA WHERE NULLIF(RTRIM(STADescription), N'') IS NOT NULL ORDER BY 1;
    ELSE IF @list = 'serviceProvider'
        SELECT RTRIM(SRVCode) AS Code, RTRIM(ISNULL(SRVName, N'')) AS Name FROM dbo.SRV ORDER BY SRVCode;
    ELSE IF @list = 'clinicGroup'
        SELECT RTRIM(ClinicGrpCode) AS Code, RTRIM(ISNULL(ClinicGrpName, N'')) AS Name FROM dbo.ClinicGrp ORDER BY ClinicGrpCode;
    ELSE
        SELECT CAST(NULL AS nvarchar(10)) AS Code, CAST(NULL AS nvarchar(10)) AS Name WHERE 1 = 0;
END
GO

------------------------------------------------------------------------------------------------------------------------------------------------- Payor Info
-- SearchPAY: code (its first two characters) and name anywhere, group and health type from the start.
CREATE OR ALTER PROCEDURE genisis.EntityPayor_Search
    @code nvarchar(4000) = NULL, @name nvarchar(4000) = NULL, @payorGroup nvarchar(4000) = NULL, @health nvarchar(4000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 2001 RTRIM(HLTCode) AS health, RTRIM(PAYCode) AS code, RTRIM(PAYCompanyName) AS name, RTRIM(PAYGRPCode) AS payorGroup,
        RTRIM(PAYTELno) AS telNo, RTRIM(PAYMainContact) AS contact
    FROM dbo.PAY
    WHERE (@code IS NULL OR PAYCode LIKE N'%' + LEFT(@code, 2) + N'%' ESCAPE N'\')
      AND (@name IS NULL OR PAYCompanyName LIKE N'%' + @name + N'%' ESCAPE N'\')
      AND (@payorGroup IS NULL OR PAYGRPCode LIKE @payorGroup + N'%' ESCAPE N'\')
      AND (@health IS NULL OR HLTCode LIKE @health + N'%' ESCAPE N'\')
    ORDER BY PAYCode;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityPayor_Get
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(HLTCode) AS health, RTRIM(PAYCode) AS code, RTRIM(PAYGRPCode) AS payorGroup, RTRIM(PAYCompanyName) AS name,
        RTRIM(PAYAddress1) AS address1, RTRIM(PAYAddress2) AS address2, RTRIM(PAYAddress3) AS address3, RTRIM(PAYContactCEO) AS ceo,
        RTRIM(PAYMainContact) AS contact, RTRIM(PAYAdmissionContact) AS admissionContact, RTRIM(PAYTELno) AS telNo, RTRIM(PAYFAXno) AS faxNo,
        RTRIM(PAYEmail) AS email, RTRIM(PAYHomePage) AS homepage, CONVERT(char(10), PAYEffDate, 103) AS effectiveDate,
        NULLIF(RTRIM(Conversion), '') AS conversion, NULLIF(RTRIM(PAYRBTax), '') AS rbTax, NULLIF(RTRIM(PAYPrePost), '') AS prePost,
        NULLIF(RTRIM(PAYCoPayment), '') AS coPayment, NULLIF(RTRIM(MBMCancelStatus), '') AS cancelStatus,
        RTRIM(PAYLastUpdateUser) AS lastUpdateUser, CONVERT(char(10), PAYLastUpdateDate, 103) AS lastUpdateDate
    FROM dbo.PAY WHERE PAYCode = @code;
END
GO

-- SavePayor. @isNew 1 adds (the code must be free), 0 changes the payor @code (health type, code and group stay as saved, as Edit locked them).
CREATE OR ALTER PROCEDURE genisis.EntityPayor_Save
    @isNew bit, @health nvarchar(4000) = NULL, @code nvarchar(4000), @payorGroup nvarchar(4000) = NULL, @name nvarchar(4000) = NULL,
    @address1 nvarchar(4000) = NULL, @address2 nvarchar(4000) = NULL, @address3 nvarchar(4000) = NULL, @ceo nvarchar(4000) = NULL,
    @contact nvarchar(4000) = NULL, @admissionContact nvarchar(4000) = NULL, @telNo nvarchar(4000) = NULL, @faxNo nvarchar(4000) = NULL,
    @email nvarchar(4000) = NULL, @homepage nvarchar(4000) = NULL, @effectiveDate datetime = NULL, @conversion nvarchar(4000) = NULL,
    @rbTax nvarchar(4000) = NULL, @prePost nvarchar(4000) = NULL, @coPayment nvarchar(4000) = NULL, @cancelStatus nvarchar(4000) = NULL,
    @user nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF @isNew = 1
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.PAY WITH (UPDLOCK, HOLDLOCK) WHERE PAYCode = @code) BEGIN SELECT 2 AS Result, @code AS Code; RETURN; END
        INSERT dbo.PAY (HLTCode, PAYCode, PAYGRPCode, PAYCompanyName, PAYAddress1, PAYAddress2, PAYAddress3, PAYContactCEO, PAYMainContact,
            PAYAdmissionContact, PAYTELno, PAYFAXno, PAYEmail, PAYHomePage, PAYEffDate, Conversion, PAYRBTax, PAYPrePost, PAYCoPayment, MBMCancelStatus,
            PAYLastUpdateUser, PAYLastUpdateDate)
        VALUES (@health, @code, @payorGroup, @name, @address1, @address2, @address3, @ceo, @contact, @admissionContact, @telNo, @faxNo, @email,
            @homepage, @effectiveDate, @conversion, @rbTax, @prePost, @coPayment, @cancelStatus, @user, GETDATE());
        SELECT 0 AS Result, @code AS Code;
        RETURN;
    END
    UPDATE dbo.PAY SET PAYCompanyName = @name, PAYAddress1 = @address1, PAYAddress2 = @address2, PAYAddress3 = @address3, PAYContactCEO = @ceo,
        PAYMainContact = @contact, PAYAdmissionContact = @admissionContact, PAYTELno = @telNo, PAYFAXno = @faxNo, PAYEmail = @email,
        PAYHomePage = @homepage, PAYEffDate = @effectiveDate, Conversion = @conversion, PAYRBTax = @rbTax, PAYPrePost = @prePost,
        PAYCoPayment = @coPayment, MBMCancelStatus = @cancelStatus, PAYLastUpdateUser = @user, PAYLastUpdateDate = GETDATE()
    WHERE PAYCode = @code;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, @code AS Code;
END
GO

-- DeletePayor: refused while a member or a premium uses the payor.
CREATE OR ALTER PROCEDURE genisis.EntityPayor_Delete
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.PAY WITH (UPDLOCK, HOLDLOCK) WHERE PAYCode = @code) BEGIN SELECT 1 AS Result, CAST(NULL AS nvarchar(200)) AS Message; RETURN; END
    IF EXISTS (SELECT 1 FROM dbo.MBM WHERE PAYCode = @code)
    BEGIN SELECT 2 AS Result, N'This record cannot be deleted because it is used in Member Table!' AS Message; RETURN; END
    IF EXISTS (SELECT 1 FROM dbo.PRM WHERE PAYCode = @code)
    BEGIN SELECT 2 AS Result, N'This record cannot be deleted because it is used in Premium Table!' AS Message; RETURN; END
    DELETE dbo.PAY WHERE PAYCode = @code;
    SELECT 0 AS Result, CAST(NULL AS nvarchar(200)) AS Message;
END
GO

------------------------------------------------------------------------------------------------------------------------------------------------- Payor Group
CREATE OR ALTER PROCEDURE genisis.EntityPayorGroup_Search
    @code nvarchar(4000) = NULL, @name nvarchar(4000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 2001 RTRIM(PAYGRPCode) AS code, RTRIM(PAYGRPName) AS name, RTRIM(PAYGRPDesc) AS description
    FROM dbo.PAYGRP
    WHERE (@code IS NULL OR PAYGRPCode LIKE N'%' + @code + N'%' ESCAPE N'\') AND (@name IS NULL OR PAYGRPName LIKE N'%' + @name + N'%' ESCAPE N'\')
    ORDER BY PAYGRPCode;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityPayorGroup_Get
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(PAYGRPCode) AS code, RTRIM(PAYGRPName) AS name, RTRIM(PAYGRPDesc) AS description,
        RTRIM(PAYGRPLastUpdatedUser) AS lastUpdateUser, CONVERT(char(10), PAYGRPLastUpdatedDate, 103) AS lastUpdateDate
    FROM dbo.PAYGRP WHERE PAYGRPCode = @code;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityPayorGroup_Save
    @isNew bit, @code nvarchar(4000), @name nvarchar(4000) = NULL, @description nvarchar(4000) = NULL, @user nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF @isNew = 1
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.PAYGRP WITH (UPDLOCK, HOLDLOCK) WHERE PAYGRPCode = @code) BEGIN SELECT 2 AS Result, @code AS Code; RETURN; END
        INSERT dbo.PAYGRP (PAYGRPCode, PAYGRPName, PAYGRPDesc, PAYGRPLastUpdatedUser, PAYGRPLastUpdatedDate) VALUES (@code, @name, @description, @user, GETDATE());
        SELECT 0 AS Result, @code AS Code;
        RETURN;
    END
    UPDATE dbo.PAYGRP SET PAYGRPName = @name, PAYGRPDesc = @description, PAYGRPLastUpdatedUser = @user, PAYGRPLastUpdatedDate = GETDATE() WHERE PAYGRPCode = @code;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, @code AS Code;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityPayorGroup_Delete
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.PAYGRP WITH (UPDLOCK, HOLDLOCK) WHERE PAYGRPCode = @code) BEGIN SELECT 1 AS Result, CAST(NULL AS nvarchar(200)) AS Message; RETURN; END
    IF EXISTS (SELECT 1 FROM dbo.PAY WHERE PAYGRPCode = @code)
    BEGIN SELECT 2 AS Result, N'This record cannot be deleted because it is used in Payor Table!' AS Message; RETURN; END
    DELETE dbo.PAYGRP WHERE PAYGRPCode = @code;
    SELECT 0 AS Result, CAST(NULL AS nvarchar(200)) AS Message;
END
GO

------------------------------------------------------------------------------------------------------------------------------------------------- Payor Branch
-- SearchBranch: branch (city) code and payor code from the start.
CREATE OR ALTER PROCEDURE genisis.EntityBranch_Search
    @branch nvarchar(4000) = NULL, @payor nvarchar(4000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 2001 RTRIM(PAYCode) AS payor, RTRIM(BRNCode) AS branch, RTRIM(BRNName) AS name, RTRIM(BRNAddress1) AS address1,
        RTRIM(BRNAddress2) AS address2, RTRIM(BRNAddress3) AS address3
    FROM dbo.BRN
    WHERE (@branch IS NULL OR BRNCode LIKE @branch + N'%' ESCAPE N'\') AND (@payor IS NULL OR PAYCode LIKE @payor + N'%' ESCAPE N'\')
    ORDER BY PAYCode, BRNCode;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityBranch_Get
    @payor nvarchar(4000), @branch nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(PAYCode) AS payor, RTRIM(BRNCode) AS branch, RTRIM(BRNName) AS name, RTRIM(BRNAddress1) AS address1, RTRIM(BRNAddress2) AS address2,
        RTRIM(BRNAddress3) AS address3, RTRIM(BRNTelNo) AS telNo, RTRIM(BRNFaxNo) AS faxNo, RTRIM(BRNEmail) AS email, RTRIM(BRNMNGName) AS manager,
        RTRIM(BRNContact) AS contact, RTRIM(BRNLastUpdateUser) AS lastUpdateUser, CONVERT(char(10), BRNLastUpdateDate, 103) AS lastUpdateDate
    FROM dbo.BRN WHERE PAYCode = @payor AND BRNCode = @branch;
END
GO

-- SaveBranch: the branch takes the payor's company name (BRNName), as the desktop did.
CREATE OR ALTER PROCEDURE genisis.EntityBranch_Save
    @isNew bit, @payor nvarchar(4000), @branch nvarchar(4000), @address1 nvarchar(4000) = NULL, @address2 nvarchar(4000) = NULL,
    @address3 nvarchar(4000) = NULL, @telNo nvarchar(4000) = NULL, @faxNo nvarchar(4000) = NULL, @email nvarchar(4000) = NULL,
    @manager nvarchar(4000) = NULL, @contact nvarchar(4000) = NULL, @user nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @name nvarchar(200) = (SELECT UPPER(RTRIM(PAYCompanyName)) FROM dbo.PAY WHERE PAYCode = @payor);
    IF @isNew = 1
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.BRN WITH (UPDLOCK, HOLDLOCK) WHERE PAYCode = @payor AND BRNCode = @branch) BEGIN SELECT 2 AS Result, @branch AS Code; RETURN; END
        INSERT dbo.BRN (PAYCode, BRNCode, BRNName, BRNAddress1, BRNAddress2, BRNAddress3, BRNTelNo, BRNFaxNo, BRNEmail, BRNMNGName, BRNContact,
            BRNLastUpdateUser, BRNLastUpdateDate)
        VALUES (@payor, @branch, @name, @address1, @address2, @address3, @telNo, @faxNo, @email, @manager, @contact, @user, GETDATE());
        SELECT 0 AS Result, @branch AS Code;
        RETURN;
    END
    UPDATE dbo.BRN SET BRNName = ISNULL(@name, BRNName), BRNAddress1 = @address1, BRNAddress2 = @address2, BRNAddress3 = @address3, BRNTelNo = @telNo,
        BRNFaxNo = @faxNo, BRNEmail = @email, BRNMNGName = @manager, BRNContact = @contact, BRNLastUpdateUser = @user, BRNLastUpdateDate = GETDATE()
    WHERE PAYCode = @payor AND BRNCode = @branch;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, @branch AS Code;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityBranch_Delete
    @payor nvarchar(4000), @branch nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.BRN WITH (UPDLOCK, HOLDLOCK) WHERE PAYCode = @payor AND BRNCode = @branch) BEGIN SELECT 1 AS Result, CAST(NULL AS nvarchar(200)) AS Message; RETURN; END
    IF EXISTS (SELECT 1 FROM dbo.MBM WHERE BRNCode = @branch AND PAYCode = @payor)
    BEGIN SELECT 2 AS Result, N'This record cannot be deleted because it is used in Member Table!' AS Message; RETURN; END
    DELETE dbo.BRN WHERE PAYCode = @payor AND BRNCode = @branch;
    SELECT 0 AS Result, CAST(NULL AS nvarchar(200)) AS Message;
END
GO

------------------------------------------------------------------------------------------------------------------------------------------------- Service Provider
CREATE OR ALTER PROCEDURE genisis.EntityServiceProvider_Search
    @code nvarchar(4000) = NULL, @name nvarchar(4000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 2001 RTRIM(SRVCode) AS code, RTRIM(SRVName) AS name, RTRIM(SRVTelNo1) AS telNo1, RTRIM(ContactPerson) AS contact
    FROM dbo.SRV
    WHERE (@code IS NULL OR SRVCode LIKE N'%' + LEFT(@code, 2) + N'%' ESCAPE N'\') AND (@name IS NULL OR SRVName LIKE N'%' + @name + N'%' ESCAPE N'\')
    ORDER BY SRVCode;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityServiceProvider_Get
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(SRVCode) AS code, RTRIM(SRVName) AS name, RTRIM(SRVAddress1) AS address1, RTRIM(SRVAddress2) AS address2, RTRIM(SRVAddress3) AS address3,
        RTRIM(ContactPerson) AS contact, RTRIM(SRVTelNo1) AS telNo1, RTRIM(SRVTelNo2) AS telNo2, RTRIM(SRVFaxNo1) AS faxNo1, RTRIM(SRVFaxNo2) AS faxNo2,
        RTRIM(TollFree) AS tollFree, RTRIM(SRVRemark) AS remark, RTRIM(SRVLastUpdateUser) AS lastUpdateUser, CONVERT(char(10), SRVLastUpdateDate, 103) AS lastUpdateDate
    FROM dbo.SRV WHERE SRVCode = @code;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityServiceProvider_Save
    @isNew bit, @code nvarchar(4000), @name nvarchar(4000) = NULL, @address1 nvarchar(4000) = NULL, @address2 nvarchar(4000) = NULL,
    @address3 nvarchar(4000) = NULL, @contact nvarchar(4000) = NULL, @telNo1 nvarchar(4000) = NULL, @telNo2 nvarchar(4000) = NULL,
    @faxNo1 nvarchar(4000) = NULL, @faxNo2 nvarchar(4000) = NULL, @tollFree nvarchar(4000) = NULL, @remark nvarchar(4000) = NULL, @user nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF @isNew = 1
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.SRV WITH (UPDLOCK, HOLDLOCK) WHERE SRVCode = @code) BEGIN SELECT 2 AS Result, @code AS Code; RETURN; END
        INSERT dbo.SRV (SRVCode, SRVName, SRVAddress1, SRVAddress2, SRVAddress3, ContactPerson, SRVTelNo1, SRVTelNo2, SRVFaxNo1, SRVFaxNo2, TollFree,
            SRVRemark, SRVLastUpdateUser, SRVLastUpdateDate)
        VALUES (@code, @name, @address1, @address2, @address3, @contact, @telNo1, @telNo2, @faxNo1, @faxNo2, @tollFree, @remark, @user, GETDATE());
        SELECT 0 AS Result, @code AS Code;
        RETURN;
    END
    UPDATE dbo.SRV SET SRVName = @name, SRVAddress1 = @address1, SRVAddress2 = @address2, SRVAddress3 = @address3, ContactPerson = @contact,
        SRVTelNo1 = @telNo1, SRVTelNo2 = @telNo2, SRVFaxNo1 = @faxNo1, SRVFaxNo2 = @faxNo2, TollFree = @tollFree, SRVRemark = @remark,
        SRVLastUpdateUser = @user, SRVLastUpdateDate = GETDATE()
    WHERE SRVCode = @code;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, @code AS Code;
END
GO

-- DeleteServiceProvider: refused while an access fee uses it. (The desktop also looked in CAS.SRVCode, a column the database does not have.)
CREATE OR ALTER PROCEDURE genisis.EntityServiceProvider_Delete
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.SRV WITH (UPDLOCK, HOLDLOCK) WHERE SRVCode = @code) BEGIN SELECT 1 AS Result, CAST(NULL AS nvarchar(200)) AS Message; RETURN; END
    IF EXISTS (SELECT 1 FROM dbo.PRV WHERE SRVCode = @code)
    BEGIN SELECT 2 AS Result, N'This record cannot be deleted because it is used in PRV Table!' AS Message; RETURN; END
    DELETE dbo.SRV WHERE SRVCode = @code;
    SELECT 0 AS Result, CAST(NULL AS nvarchar(200)) AS Message;
END
GO

------------------------------------------------------------------------------------------------------------------------------------------------- Access Fees
-- SearchPRVCharges: service provider, insured type and health type from the start. A fee is named by PRVIndex.
CREATE OR ALTER PROCEDURE genisis.EntityAccessFee_Search
    @serviceProvider nvarchar(4000) = NULL, @insured nvarchar(4000) = NULL, @health nvarchar(4000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 2001 CAST(PRVIndex AS nvarchar(20)) AS id, RTRIM(SRVCode) AS serviceProvider, RTRIM(HLTCode) AS health, RTRIM(INSCode) AS insured,
        CONVERT(varchar(30), PRVProviderCharges) AS providerCharges, CONVERT(varchar(30), PRVCaseCharges) AS caseCharges,
        CONVERT(char(10), AccessDate, 103) AS accessDate, CAST(AccessVersion AS nvarchar(20)) AS accessVersion
    FROM dbo.PRV
    WHERE (@serviceProvider IS NULL OR SRVCode LIKE @serviceProvider + N'%' ESCAPE N'\') AND (@insured IS NULL OR INSCode LIKE @insured + N'%' ESCAPE N'\')
      AND (@health IS NULL OR HLTCode LIKE @health + N'%' ESCAPE N'\')
    ORDER BY SRVCode, HLTCode, INSCode, AccessDate;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityAccessFee_Get
    @id int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CAST(PRVIndex AS nvarchar(20)) AS id, RTRIM(SRVCode) AS serviceProvider, RTRIM(HLTCode) AS health, RTRIM(INSCode) AS insured,
        CONVERT(varchar(30), PRVProviderCharges) AS providerCharges, CONVERT(varchar(30), PRVCaseCharges) AS caseCharges,
        CONVERT(char(10), AccessDate, 103) AS accessDate, CAST(AccessVersion AS nvarchar(20)) AS accessVersion,
        RTRIM(PRVLastUpdateUser) AS lastUpdateUser, CONVERT(char(10), PRVLastUpdateDate, 103) AS lastUpdateDate
    FROM dbo.PRV WHERE PRVIndex = @id;
END
GO

-- SaveProviderCharge: a new fee may not repeat the service provider, health type, insured type and access date of another. Edit changes the charges only
-- (Edit locked the codes and the date); the desktop updated the first fee with the same codes, the web the one opened.
CREATE OR ALTER PROCEDURE genisis.EntityAccessFee_Save
    @isNew bit, @id int = NULL, @serviceProvider nvarchar(4000) = NULL, @health nvarchar(4000) = NULL, @insured nvarchar(4000) = NULL,
    @providerCharges money = NULL, @caseCharges money = NULL, @accessDate datetime = NULL, @user nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF @isNew = 1
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.PRV WITH (UPDLOCK, HOLDLOCK) WHERE SRVCode = @serviceProvider AND HLTCode = @health AND INSCode = @insured AND AccessDate = @accessDate)
        BEGIN SELECT 2 AS Result, CAST(NULL AS nvarchar(20)) AS Code; RETURN; END
        INSERT dbo.PRV (SRVCode, HLTCode, INSCode, PRVProviderCharges, PRVCaseCharges, AccessDate, PRVLastUpdateUser, PRVLastUpdateDate)
        VALUES (@serviceProvider, @health, @insured, @providerCharges, @caseCharges, @accessDate, @user, GETDATE());
        SELECT 0 AS Result, CAST(SCOPE_IDENTITY() AS nvarchar(20)) AS Code;
        RETURN;
    END
    UPDATE dbo.PRV SET PRVProviderCharges = @providerCharges, PRVCaseCharges = @caseCharges, PRVLastUpdateUser = @user, PRVLastUpdateDate = GETDATE()
    WHERE PRVIndex = @id;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, CAST(@id AS nvarchar(20)) AS Code;
END
GO

-- DeleteProviderCharge. (The desktop refused a fee whose service provider was in MBM.SRVCodeList, a column the database does not have.)
CREATE OR ALTER PROCEDURE genisis.EntityAccessFee_Delete
    @id int
AS
BEGIN
    SET NOCOUNT ON;
    DELETE dbo.PRV WHERE PRVIndex = @id;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, CAST(NULL AS nvarchar(200)) AS Message;
END
GO

------------------------------------------------------------------------------------------------------------------------------------------------- Hospital Group
CREATE OR ALTER PROCEDURE genisis.EntityHospitalGroup_Search
    @code nvarchar(4000) = NULL, @name nvarchar(4000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 2001 RTRIM(HOSGrpCode) AS code, RTRIM(HOSGrpName) AS name, RTRIM(HOSGrpDesc) AS description
    FROM dbo.HOSGrp
    WHERE (@code IS NULL OR HOSGrpCode LIKE N'%' + @code + N'%' ESCAPE N'\') AND (@name IS NULL OR HOSGrpName LIKE N'%' + @name + N'%' ESCAPE N'\')
    ORDER BY HOSGrpCode;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityHospitalGroup_Get
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(HOSGrpCode) AS code, RTRIM(HOSGrpName) AS name, RTRIM(HOSGrpDesc) AS description,
        RTRIM(HOSGrpLastUpdateUser) AS lastUpdateUser, CONVERT(char(10), HOSGrpLastUpdateDate, 103) AS lastUpdateDate
    FROM dbo.HOSGrp WHERE HOSGrpCode = @code;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityHospitalGroup_Save
    @isNew bit, @code nvarchar(4000), @name nvarchar(4000) = NULL, @description nvarchar(4000) = NULL, @user nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF @isNew = 1
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.HOSGrp WITH (UPDLOCK, HOLDLOCK) WHERE HOSGrpCode = @code) BEGIN SELECT 2 AS Result, @code AS Code; RETURN; END
        INSERT dbo.HOSGrp (HOSGrpCode, HOSGrpName, HOSGrpDesc, HOSGrpLastUpdateUser, HOSGrpLastUpdateDate) VALUES (@code, @name, @description, @user, GETDATE());
        SELECT 0 AS Result, @code AS Code;
        RETURN;
    END
    UPDATE dbo.HOSGrp SET HOSGrpName = @name, HOSGrpDesc = @description, HOSGrpLastUpdateUser = @user, HOSGrpLastUpdateDate = GETDATE() WHERE HOSGrpCode = @code;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, @code AS Code;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityHospitalGroup_Delete
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.HOSGrp WITH (UPDLOCK, HOLDLOCK) WHERE HOSGrpCode = @code) BEGIN SELECT 1 AS Result, CAST(NULL AS nvarchar(200)) AS Message; RETURN; END
    IF EXISTS (SELECT 1 FROM dbo.HOS WHERE HOSGrpCode = @code)
    BEGIN SELECT 2 AS Result, N'This record cannot be deleted because it is used in Hospital Table!' AS Message; RETURN; END
    DELETE dbo.HOSGrp WHERE HOSGrpCode = @code;
    SELECT 0 AS Result, CAST(NULL AS nvarchar(200)) AS Message;
END
GO

------------------------------------------------------------------------------------------------------------------------------------------------- Group Company
-- SearchCompanyGrp (code and name anywhere; the payor is an addition). A group company is named by its code and payor (the table's key).
CREATE OR ALTER PROCEDURE genisis.EntityGroupCompany_Search
    @code nvarchar(4000) = NULL, @name nvarchar(4000) = NULL, @payor nvarchar(4000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 2001 RTRIM(CoGRPCode) AS code, RTRIM(CoGRPName) AS name, RTRIM(CoGRPPaycode) AS payor, NULLIF(RTRIM(CoGRPStatus), '') AS status,
        CONVERT(char(10), CoGRPEffDate, 103) AS effectiveDate
    FROM dbo.CompanyGRP
    WHERE (@code IS NULL OR CoGRPCode LIKE N'%' + @code + N'%' ESCAPE N'\') AND (@name IS NULL OR CoGRPName LIKE N'%' + @name + N'%' ESCAPE N'\')
      AND (@payor IS NULL OR CoGRPPaycode = @payor)
    ORDER BY CoGRPName, CoGRPPaycode;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityGroupCompany_Get
    @code nvarchar(4000), @payor nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(CoGRPCode) AS code, RTRIM(CoGRPName) AS name, RTRIM(CoGRPPaycode) AS payor, RTRIM(CoGRPAdd1) AS address1, RTRIM(CoGRPAdd2) AS address2,
        RTRIM(CoGRPAdd3) AS address3, RTRIM(CoGRPAdmContact) AS admissionContact, RTRIM(CoGRPContact) AS contact, RTRIM(CoGRPCEO) AS ceo,
        RTRIM(CoGRPPhone) AS phone, RTRIM(CoGRPFax) AS fax, RTRIM(CoGRPEmail) AS email, RTRIM(CoGRPHomepage) AS homepage,
        CONVERT(char(10), CoGRPEffDate, 103) AS effectiveDate, NULLIF(RTRIM(CoGRPTax), '') AS tax, NULLIF(RTRIM(CoGRPConversion), '') AS conversion,
        NULLIF(RTRIM(CoGRPPrePost), '') AS prePost, NULLIF(RTRIM(CoGRPStatus), '') AS status,
        RTRIM(CoGRPLastUpdateUser) AS lastUpdateUser, CONVERT(char(10), CoGRPLastUpdateDate, 103) AS lastUpdateDate
    FROM dbo.CompanyGRP WHERE CoGRPCode = @code AND CoGRPPaycode = @payor;
END
GO

-- SaveCompanyGrp. A new company's name must not be in CompanyGRP or in CISDB's GRPCompany; its code is the first letter of the name and the next number
-- of that letter in CoGrpSeq (GenerateCoGrpSeq). Status B (both) and I (in-patient) write CompanyGRP; B and O (out-patient) also write CISDB's GRPCompany
-- when that database is installed (the desktop wrote only GRPCompany for O; the web keeps the HIS row too, so the screen can list and open it).
CREATE OR ALTER PROCEDURE genisis.EntityGroupCompany_Save
    @isNew bit, @code nvarchar(4000) = NULL, @name nvarchar(4000) = NULL, @payor nvarchar(4000), @address1 nvarchar(4000) = NULL,
    @address2 nvarchar(4000) = NULL, @address3 nvarchar(4000) = NULL, @admissionContact nvarchar(4000) = NULL, @contact nvarchar(4000) = NULL,
    @ceo nvarchar(4000) = NULL, @phone nvarchar(4000) = NULL, @fax nvarchar(4000) = NULL, @email nvarchar(4000) = NULL, @homepage nvarchar(4000) = NULL,
    @effectiveDate datetime = NULL, @tax nvarchar(4000) = NULL, @conversion nvarchar(4000) = NULL, @prePost nvarchar(4000) = NULL,
    @status nvarchar(4000) = NULL, @user nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @cis bit = CASE WHEN OBJECT_ID(N'genisis.Cis_GRPCompany', N'SN') IS NOT NULL THEN 1 ELSE 0 END;
    IF @isNew = 1
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.CompanyGRP WITH (UPDLOCK, HOLDLOCK) WHERE CoGRPName = @name) BEGIN SELECT 2 AS Result, CAST(NULL AS nvarchar(10)) AS Code; RETURN; END
        IF @cis = 1 AND EXISTS (SELECT 1 FROM genisis.Cis_GRPCompany WHERE GRPCoName = @name) BEGIN SELECT 2 AS Result, CAST(NULL AS nvarchar(10)) AS Code; RETURN; END
        DECLARE @letter char(1) = UPPER(LEFT(@name, 1)), @seq nvarchar(10);
        UPDATE dbo.CoGrpSeq WITH (UPDLOCK, HOLDLOCK) SET @seq = CoGrpSeq = RIGHT('000' + CAST(CAST(CoGrpSeq AS int) + 1 AS varchar(10)), CASE WHEN CAST(CoGrpSeq AS int) + 1 > 999 THEN 4 ELSE 3 END)
        WHERE RTRIM(CoGrpCode) = @letter;
        IF @seq IS NULL
        BEGIN
            SET @seq = N'001';
            INSERT dbo.CoGrpSeq (CoGrpSeq, CoGrpCode) VALUES (@seq, @letter);
        END
        SET @code = @letter + @seq;
        IF EXISTS (SELECT 1 FROM dbo.CompanyGRP WHERE CoGRPCode = @code AND CoGRPPaycode = @payor) BEGIN SELECT 2 AS Result, @code AS Code; RETURN; END
        INSERT dbo.CompanyGRP (CoGRPCode, CoGRPName, CoGRPPaycode, CoGRPAdd1, CoGRPAdd2, CoGRPAdd3, CoGRPAdmContact, CoGRPContact, CoGRPCEO, CoGRPPhone,
            CoGRPFax, CoGRPEmail, CoGRPHomepage, CoGRPEffDate, CoGRPTax, CoGRPConversion, CoGRPPrePost, CoGRPStatus, CoGRPLastUpdateUser,
            CoGRPLastUpdateDate, CreatedBy, CreatedDate)
        VALUES (@code, @name, @payor, @address1, @address2, @address3, @admissionContact, @contact, @ceo, @phone, @fax, @email, @homepage, @effectiveDate,
            @tax, @conversion, @prePost, @status, @user, GETDATE(), @user, GETDATE());
        IF @cis = 1 AND @status IN (N'B', N'O') AND LEN(@code) <= 4 AND NOT EXISTS (SELECT 1 FROM genisis.Cis_GRPCompany WHERE GRPCoCode = @code)
            INSERT genisis.Cis_GRPCompany (GRPCoCode, GRPCoName, GRPCoPaycode, GRPCoAdd1, GRPCoAdd2, GRPCoAdd3, GRPCoAdmContact, GRPCoContact, GRPCoCEO,
                GRPCoPhone, GRPCoFax, GRPCoEmail, GRPCoHomepage, GRPCoEffDate, GRPCoTax, GRPCoConversion, GRPCoPrePost, GRPCoStatus, GRPCoLastUpdateUser,
                GRPCoLastUpdateDate)
            VALUES (@code, @name, @payor, @address1, @address2, @address3, @admissionContact, @contact, @ceo, @phone, @fax, @email, @homepage, @effectiveDate,
                @tax, @conversion, @prePost, @status, @user, GETDATE());
        SELECT 0 AS Result, @code AS Code;
        RETURN;
    END
    UPDATE dbo.CompanyGRP SET CoGRPAdd1 = @address1, CoGRPAdd2 = @address2, CoGRPAdd3 = @address3, CoGRPAdmContact = @admissionContact,
        CoGRPContact = @contact, CoGRPCEO = @ceo, CoGRPPhone = @phone, CoGRPFax = @fax, CoGRPEmail = @email, CoGRPHomepage = @homepage,
        CoGRPEffDate = @effectiveDate, CoGRPTax = @tax, CoGRPConversion = @conversion, CoGRPPrePost = @prePost, CoGRPStatus = @status,
        CoGRPLastUpdateUser = @user, CoGRPLastUpdateDate = GETDATE()
    WHERE CoGRPCode = @code AND CoGRPPaycode = @payor;
    IF @@ROWCOUNT = 0 BEGIN SELECT 1 AS Result, @code AS Code; RETURN; END
    IF @cis = 1 AND @status IN (N'B', N'O')
        UPDATE genisis.Cis_GRPCompany SET GRPCoAdd1 = @address1, GRPCoAdd2 = @address2, GRPCoAdd3 = @address3, GRPCoAdmContact = @admissionContact,
            GRPCoContact = @contact, GRPCoCEO = @ceo, GRPCoPhone = @phone, GRPCoFax = @fax, GRPCoEmail = @email, GRPCoHomepage = @homepage,
            GRPCoEffDate = @effectiveDate, GRPCoTax = @tax, GRPCoConversion = @conversion, GRPCoPrePost = @prePost, GRPCoStatus = @status,
            GRPCoLastUpdateUser = @user, GRPCoLastUpdateDate = GETDATE()
        WHERE GRPCoCode = @code;
    SELECT 0 AS Result, @code AS Code;
END
GO

------------------------------------------------------------------------------------------------------------------------------------------------- Clinic Info
-- SearchCLN: initial and name anywhere, group from the start, panel, type and 24 hours exactly.
CREATE OR ALTER PROCEDURE genisis.EntityClinic_Search
    @initial nvarchar(4000) = NULL, @name nvarchar(4000) = NULL, @panel nvarchar(4000) = NULL, @clinicGroup nvarchar(4000) = NULL,
    @type nvarchar(4000) = NULL, @open24Hours nvarchar(4000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 2001 RTRIM(CLNCode) AS code, RTRIM(CLNName) AS name, RTRIM(ClinicGrpCode) AS clinicGroup, RTRIM(CLNInitial) AS initial,
        NULLIF(RTRIM(CLNType), '') AS type, RTRIM(CLNCity) AS city, RTRIM(CLNState) AS state, NULLIF(RTRIM(CLNPanel), '') AS panel, RTRIM(CLNPhone) AS phone
    FROM dbo.CLN
    WHERE (@initial IS NULL OR CLNInitial LIKE N'%' + @initial + N'%' ESCAPE N'\') AND (@name IS NULL OR CLNName LIKE N'%' + @name + N'%' ESCAPE N'\')
      AND (@panel IS NULL OR CLNPanel = @panel) AND (@clinicGroup IS NULL OR ClinicGrpCode LIKE @clinicGroup + N'%' ESCAPE N'\')
      AND (@type IS NULL OR CLNType = @type) AND (@open24Hours IS NULL OR CLN24Hrs = @open24Hours)
    ORDER BY CLNName;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityClinic_Get
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(CLNCode) AS code, RTRIM(CLNName) AS name, RTRIM(CLNInitial) AS initial, RTRIM(ClinicGrpCode) AS clinicGroup, NULLIF(RTRIM(CLNType), '') AS type,
        RTRIM(CLNAdd1) AS address1, RTRIM(CLNAdd2) AS address2, RTRIM(CLNAdd3) AS address3, RTRIM(CLNPostCode) AS postCode, RTRIM(CLNCity) AS city,
        RTRIM(CLNState) AS state, RTRIM(CLNPhone) AS phone, RTRIM(CLNFax) AS fax, RTRIM(CLNEmail) AS email, RTRIM(CLNHomepage) AS homepage,
        RTRIM(CLNRepresentative) AS contact, RTRIM(CLNDocName) AS doctorName, CAST(CLNBNFType AS nvarchar(10)) AS benefitType,
        CONVERT(char(10), CLNReceivedDate, 103) AS receivedDate, NULLIF(RTRIM(CLNPanel), '') AS panel, NULLIF(RTRIM(CLN24Hrs), '') AS open24Hours,
        NULLIF(RTRIM(CLNXRay), '') AS xray, RTRIM(CLNForRef) AS formRef, CAST(CLNNoofDoc AS nvarchar(10)) AS doctors, RTRIM(CLNBankAcc) AS bankAccount,
        RTRIM(CLNBankName) AS bankName, RTRIM(CLNBankBrn) AS bankBranch, RTRIM(CLNAccPerson) AS accountPerson, RTRIM(CLNRemark) AS remark,
        RTRIM(CLNLastUpdateUser) AS lastUpdateUser, CONVERT(char(10), CLNLastUpdateDate, 103) AS lastUpdateDate
    FROM dbo.CLN WHERE CLNCode = @code;
END
GO

-- SaveClinic. A new clinic's code is the first letter of its initial and the next number of that letter in the maintenance CLNSeq (GenerateCLNSeq);
-- Edit keeps the code and the initial (Edit locked both).
CREATE OR ALTER PROCEDURE genisis.EntityClinic_Save
    @isNew bit, @code nvarchar(4000) = NULL, @name nvarchar(4000) = NULL, @initial nvarchar(4000) = NULL, @clinicGroup nvarchar(4000) = NULL,
    @type nvarchar(4000) = NULL, @address1 nvarchar(4000) = NULL, @address2 nvarchar(4000) = NULL, @address3 nvarchar(4000) = NULL,
    @postCode nvarchar(4000) = NULL, @city nvarchar(4000) = NULL, @state nvarchar(4000) = NULL, @phone nvarchar(4000) = NULL, @fax nvarchar(4000) = NULL,
    @email nvarchar(4000) = NULL, @homepage nvarchar(4000) = NULL, @contact nvarchar(4000) = NULL, @doctorName nvarchar(4000) = NULL,
    @benefitType int = NULL, @receivedDate datetime = NULL, @panel nvarchar(4000) = NULL, @open24Hours nvarchar(4000) = NULL, @xray nvarchar(4000) = NULL,
    @formRef nvarchar(4000) = NULL, @doctors int = NULL, @bankAccount nvarchar(4000) = NULL, @bankName nvarchar(4000) = NULL,
    @bankBranch nvarchar(4000) = NULL, @accountPerson nvarchar(4000) = NULL, @remark nvarchar(4000) = NULL, @user nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF @isNew = 1
    BEGIN
        DECLARE @letter char(1) = UPPER(LEFT(@initial, 1)), @seq nvarchar(10);
        UPDATE genisis.Maint_CLNSeq WITH (UPDLOCK, HOLDLOCK) SET @seq = CLNSeq = RIGHT('000' + CAST(CAST(CLNSeq AS int) + 1 AS varchar(10)), CASE WHEN CAST(CLNSeq AS int) + 1 > 999 THEN 4 ELSE 3 END)
        WHERE CLNCode = @letter;
        IF @seq IS NULL
        BEGIN
            SET @seq = N'001';
            INSERT genisis.Maint_CLNSeq (CLNSeq, CLNCode) VALUES (@seq, @letter);
        END
        SET @code = @letter + @seq;
        IF EXISTS (SELECT 1 FROM dbo.CLN WITH (UPDLOCK, HOLDLOCK) WHERE CLNCode = @code) BEGIN SELECT 2 AS Result, @code AS Code; RETURN; END
        INSERT dbo.CLN (CLNCode, CLNName, CLNInitial, ClinicGrpCode, CLNType, CLNAdd1, CLNAdd2, CLNAdd3, CLNPostCode, CLNCity, CLNState, CLNPhone, CLNFax,
            CLNEmail, CLNHomepage, CLNRepresentative, CLNDocName, CLNBNFType, CLNReceivedDate, CLNPanel, CLN24Hrs, CLNXRay, CLNForRef, CLNNoofDoc,
            CLNBankAcc, CLNBankName, CLNBankBrn, CLNAccPerson, CLNRemark, CLNLastUpdateUser, CLNLastUpdateDate)
        VALUES (@code, @name, @initial, @clinicGroup, @type, @address1, @address2, @address3, @postCode, @city, @state, @phone, @fax, @email, @homepage,
            @contact, @doctorName, @benefitType, @receivedDate, @panel, @open24Hours, @xray, @formRef, @doctors, @bankAccount, @bankName, @bankBranch,
            @accountPerson, @remark, @user, GETDATE());
        SELECT 0 AS Result, @code AS Code;
        RETURN;
    END
    UPDATE dbo.CLN SET CLNName = @name, ClinicGrpCode = @clinicGroup, CLNType = @type, CLNAdd1 = @address1, CLNAdd2 = @address2, CLNAdd3 = @address3,
        CLNPostCode = @postCode, CLNCity = @city, CLNState = @state, CLNPhone = @phone, CLNFax = @fax, CLNEmail = @email, CLNHomepage = @homepage,
        CLNRepresentative = @contact, CLNDocName = @doctorName, CLNBNFType = @benefitType, CLNReceivedDate = @receivedDate, CLNPanel = @panel,
        CLN24Hrs = @open24Hours, CLNXRay = @xray, CLNForRef = @formRef, CLNNoofDoc = @doctors, CLNBankAcc = @bankAccount, CLNBankName = @bankName,
        CLNBankBrn = @bankBranch, CLNAccPerson = @accountPerson, CLNRemark = @remark, CLNLastUpdateUser = @user, CLNLastUpdateDate = GETDATE()
    WHERE CLNCode = @code;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, @code AS Code;
END
GO

-- DeleteClinic (the desktop's check on MBMOthers.CLNCode was commented out).
CREATE OR ALTER PROCEDURE genisis.EntityClinic_Delete
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    DELETE dbo.CLN WHERE CLNCode = @code;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, CAST(NULL AS nvarchar(200)) AS Message;
END
GO

------------------------------------------------------------------------------------------------------------------------------------------------- Agent
-- SearchAgent: the code exactly (all when blank).
CREATE OR ALTER PROCEDURE genisis.EntityAgent_Search
    @code nvarchar(4000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 2001 RTRIM(AgentCode) AS code, RTRIM(Remarks) AS description FROM dbo.Agent WHERE (@code IS NULL OR AgentCode = @code) ORDER BY AgentCode;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityAgent_Get
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(AgentCode) AS code, RTRIM(Remarks) AS description, RTRIM(LastUpdateUser) AS lastUpdateUser, CONVERT(char(10), LastUpdateDate, 103) AS lastUpdateDate
    FROM dbo.Agent WHERE AgentCode = @code;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityAgent_Save
    @isNew bit, @code nvarchar(4000), @description nvarchar(4000) = NULL, @user nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF @isNew = 1
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.Agent WITH (UPDLOCK, HOLDLOCK) WHERE AgentCode = @code) BEGIN SELECT 2 AS Result, @code AS Code; RETURN; END
        INSERT dbo.Agent (AgentCode, Remarks, LastUpdateUser, LastUpdateDate) VALUES (@code, @description, @user, GETDATE());
        SELECT 0 AS Result, @code AS Code;
        RETURN;
    END
    UPDATE dbo.Agent SET Remarks = @description, LastUpdateUser = @user, LastUpdateDate = GETDATE() WHERE AgentCode = @code;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, @code AS Code;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityAgent_Delete
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Agent WITH (UPDLOCK, HOLDLOCK) WHERE AgentCode = @code) BEGIN SELECT 1 AS Result, CAST(NULL AS nvarchar(200)) AS Message; RETURN; END
    IF EXISTS (SELECT 1 FROM dbo.MBMOthers WHERE MBMAgentCode = @code)
    BEGIN SELECT 2 AS Result, N'This record cannot be deleted because it is used in Member Table!' AS Message; RETURN; END
    DELETE dbo.Agent WHERE AgentCode = @code;
    SELECT 0 AS Result, CAST(NULL AS nvarchar(200)) AS Message;
END
GO

------------------------------------------------------------------------------------------------------------------------------------------------- Special Approval
CREATE OR ALTER PROCEDURE genisis.EntitySpecialApproval_Search
    @code nvarchar(4000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 2001 RTRIM(SpecAppCode) AS code, RTRIM(SpecAppDesc) AS description FROM genisis.Maint_SpecApprove
    WHERE (@code IS NULL OR SpecAppCode = @code) ORDER BY SpecAppCode;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntitySpecialApproval_Get
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(SpecAppCode) AS code, RTRIM(SpecAppDesc) AS description, RTRIM(SpecLastUpdateUser) AS lastUpdateUser,
        CONVERT(char(10), SpecLastUpdateDate, 103) AS lastUpdateDate
    FROM genisis.Maint_SpecApprove WHERE SpecAppCode = @code;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntitySpecialApproval_Save
    @isNew bit, @code nvarchar(4000), @description nvarchar(4000) = NULL, @user nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF @isNew = 1
    BEGIN
        IF EXISTS (SELECT 1 FROM genisis.Maint_SpecApprove WITH (UPDLOCK, HOLDLOCK) WHERE SpecAppCode = @code) BEGIN SELECT 2 AS Result, @code AS Code; RETURN; END
        INSERT genisis.Maint_SpecApprove (SpecAppCode, SpecAppDesc, SpecLastUpdateUser, SpecLastUpdateDate) VALUES (@code, @description, @user, GETDATE());
        SELECT 0 AS Result, @code AS Code;
        RETURN;
    END
    UPDATE genisis.Maint_SpecApprove SET SpecAppDesc = @description, SpecLastUpdateUser = @user, SpecLastUpdateDate = GETDATE() WHERE SpecAppCode = @code;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, @code AS Code;
END
GO

-- DeleteSpec. (The desktop refused a code found in CASOthers.CasInd, a column the database does not have, so its delete failed.)
CREATE OR ALTER PROCEDURE genisis.EntitySpecialApproval_Delete
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    DELETE genisis.Maint_SpecApprove WHERE SpecAppCode = @code;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, CAST(NULL AS nvarchar(200)) AS Message;
END
GO

------------------------------------------------------------------------------------------------------------------------------------------------- Invoice Rec. Mode
CREATE OR ALTER PROCEDURE genisis.EntityRecMode_Search
    @code nvarchar(4000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 2001 RTRIM(RecModeCode) AS code, RTRIM(RecModeDesc) AS description FROM genisis.Maint_InvRecMode
    WHERE (@code IS NULL OR RecModeCode = @code) ORDER BY RecModeCode;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityRecMode_Get
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(RecModeCode) AS code, RTRIM(RecModeDesc) AS description, RTRIM(RecModeLastUpdateUser) AS lastUpdateUser,
        CONVERT(char(10), RecModeLastUpdateDate, 103) AS lastUpdateDate
    FROM genisis.Maint_InvRecMode WHERE RecModeCode = @code;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityRecMode_Save
    @isNew bit, @code nvarchar(4000), @description nvarchar(4000) = NULL, @user nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF @isNew = 1
    BEGIN
        IF EXISTS (SELECT 1 FROM genisis.Maint_InvRecMode WITH (UPDLOCK, HOLDLOCK) WHERE RecModeCode = @code) BEGIN SELECT 2 AS Result, @code AS Code; RETURN; END
        INSERT genisis.Maint_InvRecMode (RecModeCode, RecModeDesc, RecModeLastUpdateUser, RecModeLastUpdateDate) VALUES (@code, @description, @user, GETDATE());
        SELECT 0 AS Result, @code AS Code;
        RETURN;
    END
    UPDATE genisis.Maint_InvRecMode SET RecModeDesc = @description, RecModeLastUpdateUser = @user, RecModeLastUpdateDate = GETDATE() WHERE RecModeCode = @code;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result, @code AS Code;
END
GO

CREATE OR ALTER PROCEDURE genisis.EntityRecMode_Delete
    @code nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM genisis.Maint_InvRecMode WITH (UPDLOCK, HOLDLOCK) WHERE RecModeCode = @code) BEGIN SELECT 1 AS Result, CAST(NULL AS nvarchar(200)) AS Message; RETURN; END
    IF EXISTS (SELECT 1 FROM genisis.WS_ClaimInvoice WHERE CLMInvRecMode = @code)
    BEGIN SELECT 2 AS Result, N'This record cannot be deleted because it is used in Claim Invoice Table!' AS Message; RETURN; END
    DELETE genisis.Maint_InvRecMode WHERE RecModeCode = @code;
    SELECT 0 AS Result, CAST(NULL AS nvarchar(200)) AS Message;
END
GO
