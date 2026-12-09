-- Worksheet > Worksheet Registration and Worksheet Adjustment: limits typed into the worksheet grid (FGrid_Click of frmWorksheetRegGST2015 / frmWorksheetAdj2013).
-- Registration saves the typed limits with the rest of the version (Insert_WS_ClaimLimit, 390_worksheet_registration_save.sql). Adjustment's Save (cmdApprove_Click of frmWorksheetAdj2013)
-- writes the version again: the limits (saveLimit), the approved and member rows (saveApprove, saveMember), the Y/N row (savePayMBMStatus, WorksheetSave_PayMbmStatus) and the totals of the
-- version row (SaveClaim); the member's available limit moves by the change in what the worksheet approves (WorksheetSave_MemberBalance).

-- What Adjustment's Save checks before it writes: the version exists, it is the case's last (the desktop: "This worksheet cannot be amended"), it is not bordxed (the desktop disables Save),
-- the case's claimability, the invoices of the version and the final diagnoses; and the figures saved with it.
CREATE OR ALTER PROCEDURE genisis.WorksheetAdjustment_State
    @cas nvarchar(30), @version int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        CAST(CASE WHEN EXISTS (SELECT 1 FROM genisis.WS_Claim n WHERE n.CASNumber = c.CASNumber AND n.ClaimVersion = c.ClaimVersion + 1) THEN 0 ELSE 1 END AS bit) AS LastVersion,
        CAST(ISNULL(c.ClaimBordxStatus, 0) AS bit) AS Bordxed,
        (SELECT TOP (1) RTRIM(cs.CASClaimability) FROM dbo.CAS cs WHERE cs.CASNumber = c.CASNumber) AS Claimability,
        (SELECT TOP (1) RTRIM(CASE WHEN RTRIM(cs.MBMPatientCovID) <> N'00' AND ISNULL(RTRIM(cp.MBMCPLNCode), N'') <> N'' THEN cp.MBMCPLNCode ELSE m.PLNCode END)
         FROM dbo.CAS cs JOIN dbo.MBM m ON m.MBMNumber = cs.MBMNumber
         LEFT JOIN dbo.MBMCoveredPersons cp ON cp.MBMCNumber = cs.MBMNumber AND cp.MBMCCoverID = cs.MBMPatientCovID
         WHERE cs.CASNumber = c.CASNumber) AS PlanCode,
        (SELECT TOP (1) RTRIM(m.PAYCode) FROM dbo.CAS cs JOIN dbo.MBM m ON m.MBMNumber = cs.MBMNumber WHERE cs.CASNumber = c.CASNumber) AS PayorCode,
        (SELECT TOP (1) RTRIM(i.InvPayTo) FROM genisis.WS_CASInvoice i WHERE i.CASNumber = c.CASNumber AND i.INVWSversion = CAST(@version AS nvarchar(10)) ORDER BY i.INVIndex DESC) AS PayTo,
        (SELECT COUNT(*) FROM genisis.WS_CASInvoice i WHERE i.CASNumber = c.CASNumber AND i.INVWSversion = CAST(@version AS nvarchar(10))) AS InvoiceCount,
        (SELECT COUNT(*) FROM dbo.DIAFinal d WHERE d.CASNumber = c.CASNumber) AS FinalDiagnosisCount,
        ISNULL(c.CLMCoPayRB, 0) AS CoPayment, ISNULL(c.CLMLimitExceeded, 0) AS LimitExceeded, ISNULL(c.CLMTotalApproved, 0) AS TotalApproved,
        ISNULL(c.CLMFinalApprove, 0) AS FinalApprove, ISNULL(c.CLMPreviousBalance, 0) AS PreviousBalance
    FROM genisis.WS_Claim c
    WHERE c.CASNumber = @cas AND c.ClaimVersion = @version;
END
GO

-- One row of the version's grid tables written again: @table L the limits (ClaimLimit), A the approved (ClaimApprove), M the member (ClaimMember). A column left NULL keeps what it holds.
-- Returns 1, or 0 when the version has no row in the table.
CREATE OR ALTER PROCEDURE genisis.WorksheetAdjustment_SaveGrid
    @cas nvarchar(30), @version smallint, @table char(1),
    @CLMBoardAmt nvarchar(15) = NULL,
    @CLMICUAmt nvarchar(15) = NULL,
    @CLMServices nvarchar(15) = NULL,
    @CLMTheatre nvarchar(15) = NULL,
    @CLMMRI nvarchar(15) = NULL,
    @CLMAccPostAmt nvarchar(15) = NULL,
    @CLMAmbulance nvarchar(15) = NULL,
    @CLMOutpatient nvarchar(15) = NULL,
    @CLMMonthly nvarchar(15) = NULL,
    @CLMOrgan nvarchar(15) = NULL,
    @CLMTax nvarchar(15) = NULL,
    @CLMGuardianAmt nvarchar(15) = NULL,
    @CLMMedical nvarchar(15) = NULL,
    @CLMPhone nvarchar(15) = NULL,
    @CLMAdmin nvarchar(15) = NULL,
    @CLMHomeNCAmt nvarchar(15) = NULL,
    @CLMOthers1 nvarchar(15) = NULL,
    @CLMOthersNotCoPay nvarchar(15) = NULL,
    @CLMBoardTaxAmt nvarchar(15) = NULL,
    @CLMICUTaxAmt nvarchar(15) = NULL,
    @CLMLodgerTaxAmt nvarchar(15) = NULL,
    @CLMPreHSAmt nvarchar(15) = NULL,
    @CLMPreHosp nvarchar(15) = NULL,
    @CLMSurgicalAmt nvarchar(15) = NULL,
    @CLMAna nvarchar(15) = NULL,
    @CLMNSPreHos nvarchar(15) = NULL,
    @CLMPhysician nvarchar(15) = NULL,
    @CLMPost nvarchar(15) = NULL,
    @CLMMPreHSAmt nvarchar(15) = NULL,
    @CLMCOPreHSSum nvarchar(15) = NULL,
    @CLMCOMPreHSSum nvarchar(15) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @n int = 0;
    IF @table = 'L'
    BEGIN
        UPDATE genisis.WS_ClaimLimit SET
            CLMBoardAmt = COALESCE(@CLMBoardAmt, CLMBoardAmt),
            CLMICUAmt = COALESCE(@CLMICUAmt, CLMICUAmt),
            CLMServices = COALESCE(@CLMServices, CLMServices),
            CLMTheatre = COALESCE(@CLMTheatre, CLMTheatre),
            CLMMRI = COALESCE(@CLMMRI, CLMMRI),
            CLMAccPostAmt = COALESCE(@CLMAccPostAmt, CLMAccPostAmt),
            CLMAmbulance = COALESCE(@CLMAmbulance, CLMAmbulance),
            CLMOutpatient = COALESCE(@CLMOutpatient, CLMOutpatient),
            CLMMonthly = COALESCE(@CLMMonthly, CLMMonthly),
            CLMOrgan = COALESCE(@CLMOrgan, CLMOrgan),
            CLMTax = COALESCE(@CLMTax, CLMTax),
            CLMGuardianAmt = COALESCE(@CLMGuardianAmt, CLMGuardianAmt),
            CLMMedical = COALESCE(@CLMMedical, CLMMedical),
            CLMPhone = COALESCE(@CLMPhone, CLMPhone),
            CLMAdmin = COALESCE(@CLMAdmin, CLMAdmin),
            CLMHomeNCAmt = COALESCE(@CLMHomeNCAmt, CLMHomeNCAmt),
            CLMOthers1 = COALESCE(@CLMOthers1, CLMOthers1),
            CLMOthersNotCoPay = COALESCE(@CLMOthersNotCoPay, CLMOthersNotCoPay),
            CLMBoardTaxAmt = COALESCE(@CLMBoardTaxAmt, CLMBoardTaxAmt),
            CLMICUTaxAmt = COALESCE(@CLMICUTaxAmt, CLMICUTaxAmt),
            CLMLodgerTaxAmt = COALESCE(@CLMLodgerTaxAmt, CLMLodgerTaxAmt),
            CLMPreHSAmt = COALESCE(@CLMPreHSAmt, CLMPreHSAmt),
            CLMPreHosp = COALESCE(@CLMPreHosp, CLMPreHosp),
            CLMSurgicalAmt = COALESCE(@CLMSurgicalAmt, CLMSurgicalAmt),
            CLMAna = COALESCE(@CLMAna, CLMAna),
            CLMNSPreHos = COALESCE(@CLMNSPreHos, CLMNSPreHos),
            CLMPhysician = COALESCE(@CLMPhysician, CLMPhysician),
            CLMPost = COALESCE(@CLMPost, CLMPost),
            CLMMPreHSAmt = COALESCE(@CLMMPreHSAmt, CLMMPreHSAmt),
            CLMCOPreHSSum = COALESCE(@CLMCOPreHSSum, CLMCOPreHSSum),
            CLMCOMPreHSSum = COALESCE(@CLMCOMPreHSSum, CLMCOMPreHSSum)
        WHERE CASNumber = @cas AND CLMVersion = @version;
        SET @n = @@ROWCOUNT;
    END
    ELSE IF @table = 'A'
    BEGIN
        UPDATE genisis.WS_ClaimApprove SET
            CLMBoardAmt = COALESCE(@CLMBoardAmt, CLMBoardAmt),
            CLMICUAmt = COALESCE(@CLMICUAmt, CLMICUAmt),
            CLMServices = COALESCE(@CLMServices, CLMServices),
            CLMTheatre = COALESCE(@CLMTheatre, CLMTheatre),
            CLMMRI = COALESCE(@CLMMRI, CLMMRI),
            CLMAccPostAmt = COALESCE(@CLMAccPostAmt, CLMAccPostAmt),
            CLMAmbulance = COALESCE(@CLMAmbulance, CLMAmbulance),
            CLMOutpatient = COALESCE(@CLMOutpatient, CLMOutpatient),
            CLMMonthly = COALESCE(@CLMMonthly, CLMMonthly),
            CLMOrgan = COALESCE(@CLMOrgan, CLMOrgan),
            CLMTax = COALESCE(@CLMTax, CLMTax),
            CLMGuardianAmt = COALESCE(@CLMGuardianAmt, CLMGuardianAmt),
            CLMMedical = COALESCE(@CLMMedical, CLMMedical),
            CLMPhone = COALESCE(@CLMPhone, CLMPhone),
            CLMAdmin = COALESCE(@CLMAdmin, CLMAdmin),
            CLMHomeNCAmt = COALESCE(@CLMHomeNCAmt, CLMHomeNCAmt),
            CLMOthers1 = COALESCE(@CLMOthers1, CLMOthers1),
            CLMOthersNotCoPay = COALESCE(@CLMOthersNotCoPay, CLMOthersNotCoPay),
            CLMBoardTaxAmt = COALESCE(@CLMBoardTaxAmt, CLMBoardTaxAmt),
            CLMICUTaxAmt = COALESCE(@CLMICUTaxAmt, CLMICUTaxAmt),
            CLMLodgerTaxAmt = COALESCE(@CLMLodgerTaxAmt, CLMLodgerTaxAmt),
            CLMPreHSAmt = COALESCE(@CLMPreHSAmt, CLMPreHSAmt),
            CLMPreHosp = COALESCE(@CLMPreHosp, CLMPreHosp),
            CLMSurgicalAmt = COALESCE(@CLMSurgicalAmt, CLMSurgicalAmt),
            CLMAna = COALESCE(@CLMAna, CLMAna),
            CLMNSPreHos = COALESCE(@CLMNSPreHos, CLMNSPreHos),
            CLMPhysician = COALESCE(@CLMPhysician, CLMPhysician),
            CLMPost = COALESCE(@CLMPost, CLMPost),
            CLMMPreHSAmt = COALESCE(@CLMMPreHSAmt, CLMMPreHSAmt),
            CLMCOPreHSSum = COALESCE(@CLMCOPreHSSum, CLMCOPreHSSum),
            CLMCOMPreHSSum = COALESCE(@CLMCOMPreHSSum, CLMCOMPreHSSum)
        WHERE CASNumber = @cas AND CLMVersion = @version;
        SET @n = @@ROWCOUNT;
    END
    ELSE IF @table = 'M'
    BEGIN
        UPDATE genisis.WS_ClaimMember SET
            CLMBoardAmt = COALESCE(@CLMBoardAmt, CLMBoardAmt),
            CLMICUAmt = COALESCE(@CLMICUAmt, CLMICUAmt),
            CLMServices = COALESCE(@CLMServices, CLMServices),
            CLMTheatre = COALESCE(@CLMTheatre, CLMTheatre),
            CLMMRI = COALESCE(@CLMMRI, CLMMRI),
            CLMAccPostAmt = COALESCE(@CLMAccPostAmt, CLMAccPostAmt),
            CLMAmbulance = COALESCE(@CLMAmbulance, CLMAmbulance),
            CLMOutpatient = COALESCE(@CLMOutpatient, CLMOutpatient),
            CLMMonthly = COALESCE(@CLMMonthly, CLMMonthly),
            CLMOrgan = COALESCE(@CLMOrgan, CLMOrgan),
            CLMTax = COALESCE(@CLMTax, CLMTax),
            CLMGuardianAmt = COALESCE(@CLMGuardianAmt, CLMGuardianAmt),
            CLMMedical = COALESCE(@CLMMedical, CLMMedical),
            CLMPhone = COALESCE(@CLMPhone, CLMPhone),
            CLMAdmin = COALESCE(@CLMAdmin, CLMAdmin),
            CLMHomeNCAmt = COALESCE(@CLMHomeNCAmt, CLMHomeNCAmt),
            CLMOthers1 = COALESCE(@CLMOthers1, CLMOthers1),
            CLMOthersNotCoPay = COALESCE(@CLMOthersNotCoPay, CLMOthersNotCoPay),
            CLMBoardTaxAmt = COALESCE(@CLMBoardTaxAmt, CLMBoardTaxAmt),
            CLMICUTaxAmt = COALESCE(@CLMICUTaxAmt, CLMICUTaxAmt),
            CLMLodgerTaxAmt = COALESCE(@CLMLodgerTaxAmt, CLMLodgerTaxAmt),
            CLMPreHSAmt = COALESCE(@CLMPreHSAmt, CLMPreHSAmt),
            CLMPreHosp = COALESCE(@CLMPreHosp, CLMPreHosp),
            CLMSurgicalAmt = COALESCE(@CLMSurgicalAmt, CLMSurgicalAmt),
            CLMAna = COALESCE(@CLMAna, CLMAna),
            CLMNSPreHos = COALESCE(@CLMNSPreHos, CLMNSPreHos),
            CLMPhysician = COALESCE(@CLMPhysician, CLMPhysician),
            CLMPost = COALESCE(@CLMPost, CLMPost),
            CLMMPreHSAmt = COALESCE(@CLMMPreHSAmt, CLMMPreHSAmt),
            CLMCOPreHSSum = COALESCE(@CLMCOPreHSSum, CLMCOPreHSSum),
            CLMCOMPreHSSum = COALESCE(@CLMCOMPreHSSum, CLMCOMPreHSSum)
        WHERE CASNumber = @cas AND CLMVersion = @version;
        SET @n = @@ROWCOUNT;
    END
    ELSE
    BEGIN
        RAISERROR(N'Unknown worksheet table %s.', 16, 1, @table);
        RETURN;
    END
    SELECT CAST(CASE WHEN @n > 0 THEN 1 ELSE 0 END AS int);
END
GO

-- The totals of the version row that follow from the grid (SaveClaim): total actual and approved, final approve, co-payment, limit exceeded, excess, reimbursement and the payable to the hospital and to
-- the member. Returns 1, or 0 when the version has no row.
CREATE OR ALTER PROCEDURE genisis.WorksheetAdjustment_SaveTotals
    @cas nvarchar(30), @version int,
    @CLMTotalActual money, @CLMTotalApproved money, @CLMFinalApprove money, @CLMCoPayRB money, @CLMLimitExceeded money, @CLMExcess money, @CLMReimburse money,
    @CLMPayableByMedix2H money, @CLMPayableByMedix2M money
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE genisis.WS_Claim SET
        CLMTotalActual = @CLMTotalActual, CLMTotalApproved = @CLMTotalApproved, CLMFinalApprove = @CLMFinalApprove, CLMCoPayRB = @CLMCoPayRB, CLMLimitExceeded = @CLMLimitExceeded,
        CLMExcess = @CLMExcess, CLMReimburse = @CLMReimburse, CLMPayableByMedix2H = @CLMPayableByMedix2H, CLMPayableByMedix2M = @CLMPayableByMedix2M
    WHERE CASNumber = @cas AND ClaimVersion = @version;
    SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS int);
END
GO
