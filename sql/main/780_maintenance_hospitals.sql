-- Maintenance > Entity > Hospital (rebuilt: the desktop's "Maintenance > Entity" item MaintenanceGeneral had no migrated screen). Lists, adds and changes the
-- hospitals of dbo.HOS, so a new hospital can be created before it is put in a payor's panel (Panel Hospital Maintenance).
-- dbo.HOS's primary key is HOSName; HOSCode is what the other tables use (PanelHospitals, PLNPanelHospitals, claims), so a saved hospital's code is never
-- changed, and a new hospital must not reuse an existing code. The payor-specific codes (Etiqa, Zurich, GE Takaful, MAA, clinic, POS) are kept as they are.

-- The hospital groups (dbo.HOSGrp).
CREATE OR ALTER PROCEDURE genisis.Hospital_Groups
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(HOSGrpCode) AS Code, RTRIM(ISNULL(HOSGrpName, N'')) AS Name FROM dbo.HOSGrp WHERE NULLIF(RTRIM(HOSGrpCode), N'') IS NOT NULL ORDER BY HOSGrpCode;
END
GO

-- The states (dbo.tblState, the active ones), offered as suggestions: the hospitals' own state names vary.
CREATE OR ALTER PROCEDURE genisis.Hospital_States
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(State) AS Name FROM dbo.tblState WHERE ISNULL(Status, 'A') = 'A' AND NULLIF(RTRIM(State), N'') IS NOT NULL ORDER BY State;
END
GO

-- The hospitals whose code or name holds @text (all when NULL), of one status (P private, G government, O overseas) when given.
CREATE OR ALTER PROCEDURE genisis.Hospital_Search
    @text nvarchar(200) = NULL, @status char(1) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(HOSCode) AS Code, RTRIM(HOSName) AS Name, HOSName AS [Key], RTRIM(HOSState) AS State, RTRIM(HOSTown) AS Town, RTRIM(HOSTelNo) AS TelNo,
        NULLIF(RTRIM(HOSStatus), '') AS Status, NULLIF(RTRIM(HOSPanel), '') AS Panel, RTRIM(HOSGrpCode) AS GroupCode
    FROM dbo.HOS
    WHERE (@text IS NULL OR HOSCode LIKE N'%' + @text + N'%' ESCAPE N'\' OR HOSName LIKE N'%' + @text + N'%' ESCAPE N'\')
      AND (@status IS NULL OR HOSStatus = @status)
    ORDER BY HOSName;
END
GO

-- One hospital, by its name exactly as stored (the table's key: [Key] in the search; a few names end in a line break or tab), or no row.
CREATE OR ALTER PROCEDURE genisis.Hospital_Get
    @name nvarchar(200)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(HOSCode) AS Code, RTRIM(HOSName) AS Name, HOSName AS [Key], RTRIM(HOSAccCode) AS AccountCode, RTRIM(HOSGrpCode) AS GroupCode,
        RTRIM(HOSAdd1) AS Address1, RTRIM(HOSAdd2) AS Address2, RTRIM(HOSAdd3) AS Address3, RTRIM(HOSState) AS State, RTRIM(HOSTown) AS Town,
        RTRIM(HOSTelNo) AS TelNo, RTRIM(HOSFaxNo) AS FaxNo, RTRIM(HOSFaxNoDischarge) AS FaxNoDischarge, RTRIM(HOSEmail) AS Email,
        RTRIM(HosBillingEmail) AS BillingEmail, RTRIM(HOSHomepage) AS Homepage, RTRIM(HOSContact) AS Contact, RTRIM(HOSDocName) AS DoctorName,
        RTRIM(HOSRemark) AS Remark, RTRIM(HOSPayee) AS Payee, NULLIF(RTRIM(HOSStatus), '') AS Status, NULLIF(RTRIM(HOSPanel), '') AS Panel,
        NULLIF(RTRIM(HOSDiscInd), '') AS Discount, HOSRoomandBoard AS RoomAndBoard, HOSMinDeposit AS MinDeposit,
        RTRIM(HOSGenManager) AS GeneralManager, RTRIM(HOSGMTelNo) AS GeneralManagerTelNo, RTRIM(HOSAdmin) AS Administrator, RTRIM(HOSAdminTelNo) AS AdministratorTelNo,
        RTRIM(HOSAdmission) AS Admission, RTRIM(HOSAdmissionTelNo) AS AdmissionTelNo, RTRIM(HOSMarketting) AS Marketing, RTRIM(HOSMarkettingTelNo) AS MarketingTelNo,
        RTRIM(HOSCreditControl) AS CreditControl, RTRIM(HOSCreditControlTelNo) AS CreditControlTelNo, RTRIM(Latitude) AS Latitude, RTRIM(Longitude) AS Longitude,
        RTRIM(HOSLastUpdateUser) AS LastUpdateUser, HOSLastUpdateDate AS LastUpdateDate
    FROM dbo.HOS WHERE HOSName = @name;
END
GO

-- Adds a hospital (@originalName NULL) or changes the one named @originalName (its code is kept). Result: 0 saved; -1 another hospital has the code;
-- -2 another hospital has the name; -3 the hospital to change is not found.
CREATE OR ALTER PROCEDURE genisis.Hospital_Save
    @originalName nvarchar(200) = NULL, @code nvarchar(10), @name nvarchar(200), @accountCode nvarchar(20) = NULL, @groupCode char(8) = NULL,
    @address1 nvarchar(400) = NULL, @address2 nvarchar(400) = NULL, @address3 nvarchar(400) = NULL, @state nvarchar(100) = NULL, @town nvarchar(100) = NULL,
    @telNo nvarchar(24) = NULL, @faxNo nvarchar(24) = NULL, @faxNoDischarge nvarchar(24) = NULL, @email nvarchar(200) = NULL, @billingEmail nvarchar(200) = NULL,
    @homepage nvarchar(200) = NULL, @contact nvarchar(400) = NULL, @doctorName nvarchar(400) = NULL, @remark nvarchar(400) = NULL, @payee nvarchar(200) = NULL,
    @status char(1) = NULL, @panel char(1) = NULL, @discount char(1) = NULL, @roomAndBoard money = NULL, @minDeposit money = NULL,
    @generalManager nvarchar(100) = NULL, @generalManagerTelNo nvarchar(24) = NULL, @administrator nvarchar(100) = NULL, @administratorTelNo nvarchar(24) = NULL,
    @admission nvarchar(100) = NULL, @admissionTelNo nvarchar(24) = NULL, @marketing nvarchar(100) = NULL, @marketingTelNo nvarchar(24) = NULL,
    @creditControl nvarchar(100) = NULL, @creditControlTelNo nvarchar(24) = NULL, @latitude nvarchar(100) = NULL, @longitude nvarchar(100) = NULL,
    @user nvarchar(20)
AS
BEGIN
    SET NOCOUNT ON;
    IF @originalName IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.HOS WITH (UPDLOCK, HOLDLOCK) WHERE HOSName = @originalName)
    BEGIN
        SELECT -3 AS Result;
        RETURN;
    END
    IF EXISTS (SELECT 1 FROM dbo.HOS WITH (UPDLOCK, HOLDLOCK) WHERE HOSName = @name AND (@originalName IS NULL OR HOSName <> @originalName))
    BEGIN
        SELECT -2 AS Result;
        RETURN;
    END
    IF @originalName IS NULL AND EXISTS (SELECT 1 FROM dbo.HOS WITH (UPDLOCK, HOLDLOCK) WHERE HOSCode = @code)
    BEGIN
        SELECT -1 AS Result;
        RETURN;
    END
    IF @originalName IS NULL
    BEGIN
        INSERT dbo.HOS (HOSCode, HOSName, HOSAccCode, HOSGrpCode, HOSAdd1, HOSAdd2, HOSAdd3, HOSState, HOSTown, HOSTelNo, HOSFaxNo, HOSFaxNoDischarge, HOSEmail,
            HosBillingEmail, HOSHomepage, HOSContact, HOSDocName, HOSRemark, HOSPayee, HOSStatus, HOSPanel, HOSDiscInd, HOSRoomandBoard, HOSMinDeposit,
            HOSGenManager, HOSGMTelNo, HOSAdmin, HOSAdminTelNo, HOSAdmission, HOSAdmissionTelNo, HOSMarketting, HOSMarkettingTelNo, HOSCreditControl,
            HOSCreditControlTelNo, Latitude, Longitude, HOSLastUpdateUser, HOSLastUpdateDate)
        VALUES (@code, @name, @accountCode, @groupCode, @address1, @address2, @address3, @state, @town, @telNo, @faxNo, @faxNoDischarge, @email,
            @billingEmail, @homepage, @contact, @doctorName, @remark, @payee, @status, @panel, @discount, @roomAndBoard, @minDeposit,
            @generalManager, @generalManagerTelNo, @administrator, @administratorTelNo, @admission, @admissionTelNo, @marketing, @marketingTelNo, @creditControl,
            @creditControlTelNo, @latitude, @longitude, @user, GETDATE());
        SELECT 0 AS Result;
        RETURN;
    END
    UPDATE dbo.HOS SET HOSName = @name, HOSAccCode = @accountCode, HOSGrpCode = @groupCode, HOSAdd1 = @address1, HOSAdd2 = @address2, HOSAdd3 = @address3,
        HOSState = @state, HOSTown = @town, HOSTelNo = @telNo, HOSFaxNo = @faxNo, HOSFaxNoDischarge = @faxNoDischarge, HOSEmail = @email,
        HosBillingEmail = @billingEmail, HOSHomepage = @homepage, HOSContact = @contact, HOSDocName = @doctorName, HOSRemark = @remark, HOSPayee = @payee,
        HOSStatus = @status, HOSPanel = @panel, HOSDiscInd = @discount, HOSRoomandBoard = @roomAndBoard, HOSMinDeposit = @minDeposit,
        HOSGenManager = @generalManager, HOSGMTelNo = @generalManagerTelNo, HOSAdmin = @administrator, HOSAdminTelNo = @administratorTelNo,
        HOSAdmission = @admission, HOSAdmissionTelNo = @admissionTelNo, HOSMarketting = @marketing, HOSMarkettingTelNo = @marketingTelNo,
        HOSCreditControl = @creditControl, HOSCreditControlTelNo = @creditControlTelNo, Latitude = @latitude, Longitude = @longitude,
        HOSLastUpdateUser = @user, HOSLastUpdateDate = GETDATE()
    WHERE HOSName = @originalName;
    SELECT 0 AS Result;
END
GO
