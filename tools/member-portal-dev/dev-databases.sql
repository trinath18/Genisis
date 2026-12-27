-- DEVELOPMENT ONLY. Creates small copies of the HIS databases with fictional people, so the member portal can be run and tested without the real ones.
-- Only the tables and columns the portal reads are here, with the types of the real schema. It refuses to run on a server that already has HISDB.
SET NOCOUNT ON;
IF DB_ID(N'HISDB') IS NOT NULL OR DB_ID(N'HISMaintenance') IS NOT NULL OR DB_ID(N'HISWorkSheet') IS NOT NULL OR DB_ID(N'HISPayment') IS NOT NULL
BEGIN
    RAISERROR(N'STOPPED: this server already has HIS databases. This script is for an empty development server.', 16, 1);
    SET NOEXEC ON;
END
GO
CREATE DATABASE HISMaintenance;
CREATE DATABASE HISWorkSheet;
CREATE DATABASE HISPayment;
CREATE DATABASE HISDB;
ALTER DATABASE HISDB SET COMPATIBILITY_LEVEL = 100;
ALTER DATABASE HISMaintenance SET COMPATIBILITY_LEVEL = 100;
ALTER DATABASE HISWorkSheet SET COMPATIBILITY_LEVEL = 100;
ALTER DATABASE HISPayment SET COMPATIBILITY_LEVEL = 100;
GO
USE HISMaintenance;
GO
CREATE TABLE dbo.CASLG (CASENo nvarchar(15) NOT NULL, LGNo numeric(18, 0) NOT NULL, LGDate datetime, LGAmt money, LGIssuedBy nvarchar(50), LGRemark nvarchar(200), LGStatus char(1), LGPurpose nvarchar(50), LGIndicator char(1));
GO
USE HISWorkSheet;
GO
CREATE TABLE dbo.Claim (CASNumber nvarchar(15) NOT NULL, ClaimVersion int NOT NULL, ClaimStatus char(1), ClaimOpenDate datetime, ClaimCloseDate datetime, CLMTotalActual money, CLMTotalApproved money,
    CLMFinalApprove money, CLMExcess money, CLMCoPayRB money, CLMLimitExceeded money, CLMPayableByMedix2H money, CLMPayableByMedix2M money, CLMWSStatus char(2), BordxRefNo nvarchar(20));
DECLARE @columns nvarchar(max) = N'CLMBoardAmt nvarchar(30), CLMICUAmt nvarchar(30), CLMServices nvarchar(30), CLMTheatre nvarchar(30), CLMMRI nvarchar(30), CLMPreHSAmt nvarchar(30), CLMPreHosp nvarchar(30),
    CLMSurgicalAmt nvarchar(30), CLMAna nvarchar(30), CLMNSPreHos nvarchar(30), CLMPhysician nvarchar(30), CLMPost nvarchar(30), CLMMPreHSAmt nvarchar(30), CLMAccPostAmt nvarchar(30), CLMAmbulance nvarchar(30),
    CLMOutpatient nvarchar(30), CLMMonthly nvarchar(30), CLMOrgan nvarchar(30), CLMTax nvarchar(30), CLMGuardianAmt nvarchar(30), CLMMedical nvarchar(30), CLMPhone nvarchar(30), CLMAdmin nvarchar(30),
    CLMHomeNCAmt nvarchar(30), CLMOthers1 nvarchar(30), CLMOthersNotCoPay nvarchar(30), CLMBoardTaxAmt nvarchar(30), CLMICUTaxAmt nvarchar(30), CLMLodgerTaxAmt nvarchar(30)';
EXEC (N'CREATE TABLE dbo.ClaimActual (CASNumber nvarchar(15) NOT NULL, CLMVersion int NOT NULL, ' + @columns + N'); CREATE TABLE dbo.ClaimApprove (CASNumber nvarchar(15) NOT NULL, CLMVersion int NOT NULL, ' + @columns + N');');
GO
USE HISPayment;
GO
CREATE TABLE dbo.Payment2HOS (CASNumber nvarchar(15), ClaimVersion int, PVHOSDate datetime, PVPayHOSStatus char(1), PVStatus char(1), HOSPaidAmt money);
CREATE TABLE dbo.Payment2MBM (CASNumber nvarchar(15), ClaimVersion int, PVDate datetime, PVPayMBMStatus char(1), PVStatus char(1), MBMPaidAmt money);
GO
USE HISDB;
GO
CREATE TABLE dbo.MBM (MBMNumber nvarchar(15) NOT NULL PRIMARY KEY, MBMPolicyNo nvarchar(25), MBMName nvarchar(60), PAYCode char(2), MBMDOB datetime, MBMSex char(1), MBMPayorEffDate datetime, MBMPayorExpDate datetime,
    INSCode char(2), PLNCode nvarchar(4), MBMAvailableLimit money, MBMMemberType nvarchar(1), HLTCode nvarchar(2), MBMDataStatus nchar(1), MBMCOVID char(2), MBMStatus nchar(1));
CREATE TABLE dbo.MBMTwo (MBMNumber nvarchar(15) NOT NULL PRIMARY KEY, MBMEmail nvarchar(50), MBMTelnoH nvarchar(12), MBMTelNoM nvarchar(15), MBMCancelDate datetime);
CREATE TABLE dbo.MBMOthers (MBMNumber nvarchar(15) NOT NULL PRIMARY KEY, MBMGroupCompany nvarchar(150), MBMFirstJoinedDate datetime);
CREATE TABLE dbo.MBMCoveredPersons (MBMCNumber nvarchar(15) NOT NULL, MBMCCoverID nvarchar(5) NOT NULL, MBMCPLNCode nvarchar(4), MBMCName nvarchar(60), MBMCDOB datetime, MBMCSex char(1), MBMCRELCode char(1),
    MBMCStatus char(1), MBMCAnnualLimit money, MBMCAvailableLimit money, MBMCEffDate datetime, MBMCExpDate datetime, MBMCCancelDate datetime, MBMCDateJoin datetime, PRIMARY KEY (MBMCNumber, MBMCCoverID));
CREATE TABLE dbo.REL (RELCode nvarchar(1) NOT NULL, RELDescription nvarchar(100));
CREATE TABLE dbo.PLN (PLNCode nvarchar(4), PLNDescription nvarchar(200), HLTCode nvarchar(2), PAYCode nvarchar(2), PLNEffDate datetime, AnnLmtIND char(1), PLNRBType nvarchar(50), ProductName nvarchar(50));
CREATE TABLE dbo.PAY (PAYCode nvarchar(2), HLTCode nvarchar(2), PAYCompanyName nvarchar(50), PAYChkHosp char(1));
CREATE TABLE dbo.AnnualLimit (PLNCode nvarchar(4), INSCode nvarchar(2), HLTCode nvarchar(2), AnnLimit money, SuppLimit money, AnnualEffDate datetime, SuppLimitStatus varchar(1));
CREATE TABLE dbo.HOS (HOSCode nvarchar(7), HOSName nvarchar(100), HOSAdd1 nvarchar(200), HOSAdd2 nvarchar(200), HOSAdd3 nvarchar(200), HOSState nvarchar(50), HOSTown nvarchar(50), HOSTelNo nvarchar(12), HOSStatus char(1));
CREATE TABLE dbo.PanelHospitals (HosPanelCode varchar(50), HOSCode nvarchar(5), PayCode nvarchar(2));
CREATE TABLE dbo.CAS (CASNumber nvarchar(15) NOT NULL PRIMARY KEY, MBMNumber nvarchar(15), MBMPatientCovID char(2), CASStatus char(1), CASDischargeDate datetime, CaseRegDate datetime, CASDateAdmitted datetime,
    CASHOSCode nvarchar(10), CASClaimability char(2), CASStayType char(10), CASPAYType char(10), CASPending char(1));
CREATE TABLE dbo.CASRepudiation (CASNumber nvarchar(15), CASREPReasons1 nvarchar(500), CASREPReasons2 nvarchar(500), CASREPReasons3 nvarchar(500), CASREPDate datetime);
CREATE TABLE dbo.BNF (BNFCode nvarchar(10), BNFdescription nvarchar(100), HLTCode char(2), INSCode char(2), PLNCode char(10), BNFNoOfDays smallint, BNFClaimAbleAmount nvarchar(15), BNFRMPerDis nvarchar(15), BNFEffDate datetime);
CREATE TABLE dbo.BNFSub (BNFSubCode nvarchar(10), BNFSubName nvarchar(100), CATDescription nvarchar(100));
GO
CREATE VIEW dbo.VIEW_BNF AS SELECT BNFdescription, BNFCode, HLTCode, INSCode, BNFNoOfDays, BNFClaimAbleAmount, BNFRMPerDis, PLNCode, BNFEffDate FROM dbo.BNF;
GO
CREATE VIEW dbo.view_bnf_cat_subcat AS SELECT BNFSubCode, BNFSubName, CATDescription FROM dbo.BNFSub;
GO
CREATE SCHEMA genisis AUTHORIZATION dbo;
GO
CREATE SYNONYM genisis.Maint_CASLG FOR HISMaintenance.dbo.CASLG;
CREATE SYNONYM genisis.WS_Claim FOR HISWorkSheet.dbo.Claim;
CREATE SYNONYM genisis.WS_ClaimActual FOR HISWorkSheet.dbo.ClaimActual;
CREATE SYNONYM genisis.WS_ClaimApprove FOR HISWorkSheet.dbo.ClaimApprove;
CREATE SYNONYM genisis.Pay_Payment2HOS FOR HISPayment.dbo.Payment2HOS;
CREATE SYNONYM genisis.Pay_Payment2MBM FOR HISPayment.dbo.Payment2MBM;
GO
-- Same as sql/main/260_worksheet_enquiry.sql.
CREATE FUNCTION genisis.Worksheet_Amount (@s nvarchar(60))
RETURNS decimal(18, 2)
AS
BEGIN
    DECLARE @t nvarchar(60) = REPLACE(REPLACE(LTRIM(RTRIM(ISNULL(@s, N''))), N',', N''), N' ', N'');
    DECLARE @neg bit = CASE WHEN LEFT(@t, 1) = N'(' AND RIGHT(@t, 1) = N')' THEN 1 ELSE 0 END;
    IF @neg = 1 SET @t = SUBSTRING(@t, 2, LEN(@t) - 2);
    RETURN CASE
        WHEN @t = N'' OR LEN(@t) > 15 OR @t LIKE N'%[^0-9.-]%' OR @t NOT LIKE N'%[0-9]%'
          OR @t LIKE N'%.%.%' OR @t LIKE N'%-%-%' OR (@t LIKE N'%-%' AND LEFT(@t, 1) <> N'-') THEN 0
        WHEN @neg = 1 THEN -ABS(CAST(@t AS decimal(18, 2)))
        ELSE CAST(@t AS decimal(18, 2))
    END;
END
GO

-- Fictional data. Dates are relative to today, so the policy is always in force.
DECLARE @t datetime = CAST(CAST(GETDATE() AS date) AS datetime);
DECLARE @eff datetime = DATEADD(day, -270, @t), @exp datetime = DATEADD(day, 94, @t);
INSERT dbo.REL VALUES (N'1', N'Spouse'), (N'2', N'Child');
INSERT dbo.PAY VALUES (N'ZZ', N'I', N'Example Insurance Berhad', 'Y'), (N'YY', N'I', N'Sample Takaful Berhad', 'N');
INSERT dbo.PLN VALUES (N'SP1', N'Silver Plus hospitalisation plan', N'I', N'ZZ', '20200101', 'Y', N'Semi-private', N'Silver Plus'), (N'BA1', N'Basic plan', N'I', N'YY', '20200101', 'Y', N'Standard', N'Basic');
INSERT dbo.AnnualLimit VALUES (N'SP1', N'F', N'I', 60000, 50000, '20200101', 'C'), (N'BA1', N'F', N'I', 20000, 20000, '20200101', 'A');
INSERT dbo.MBM VALUES
    (N'ZZ2600204518', N'GP-2026-0418', N'ALEX MORGAN', 'ZZ', '19860314', 'M', @eff, @exp, 'F', N'SP1', 58900, N'Q', N'I', N'A', '00', N'A'),
    (N'YY2600000777', N'TK-2026-0099', N'JORDAN LEE', 'YY', '19790505', 'F', @eff, @exp, 'F', N'BA1', 12500, N'Q', N'I', N'A', '00', N'A'),
    (N'ZZ2600000900', N'GP-2026-0418', N'CASEY REED', 'ZZ', '19900101', 'F', @eff, @exp, 'I', N'SP1', 60000, N'P', N'I', N'D', '00', N'D');
INSERT dbo.MBMTwo VALUES (N'ZZ2600204518', N'alex.morgan@example.com', NULL, N'0120000001', NULL), (N'YY2600000777', N'jordan.lee@example.com', NULL, NULL, NULL), (N'ZZ2600000900', N'casey.reed@example.com', NULL, NULL, NULL);
INSERT dbo.MBMOthers VALUES (N'ZZ2600204518', N'Northwind Logistics', DATEADD(year, -2, @eff)), (N'YY2600000777', NULL, @eff);
INSERT dbo.MBMCoveredPersons VALUES
    (N'ZZ2600204518', N'01', N'SP1', N'PRIYA MORGAN', '19880902', 'F', '1', 'A', 50000, 43600, @eff, @exp, NULL, DATEADD(year, -2, @eff)),
    (N'ZZ2600204518', N'02', N'SP1', N'SAM MORGAN', DATEADD(day, -4400, @t), 'M', '2', 'A', 50000, 46400, @eff, @exp, NULL, DATEADD(year, -2, @eff)),
    (N'ZZ2600204518', N'03', N'SP1', N'LEAH MORGAN', DATEADD(day, -2750, @t), 'F', '2', 'A', 50000, 50000, @eff, @exp, NULL, DATEADD(year, -2, @eff)),
    (N'ZZ2600204518', N'04', N'SP1', N'NOAH MORGAN', DATEADD(day, -9000, @t), 'M', '2', 'C', 50000, 50000, DATEADD(year, -2, @eff), @exp, DATEADD(day, -60, @t), DATEADD(year, -2, @eff)),
    (N'YY2600000777', N'01', N'BA1', N'ROBIN LEE', '19800707', 'M', '1', 'A', 20000, 20000, @eff, @exp, NULL, @eff);
INSERT dbo.HOS VALUES
    (N'H001', N'ST. BRIGID GENERAL HOSPITAL', N'1 Example Road', NULL, NULL, N'Selangor', N'Northside', N'0300000001', 'P'), (N'H002', N'LAKEVIEW MEDICAL CENTRE', N'2 Example Road', NULL, NULL, N'Selangor', N'Lakeview', N'0300000002', 'P'),
    (N'H003', N'HARBOUR CHILDREN''S HOSPITAL', N'3 Example Road', NULL, NULL, N'Penang', N'Harbour District', N'0400000003', 'P'), (N'H004', N'RIVERSIDE WOMEN''S HOSPITAL', N'4 Example Road', NULL, NULL, N'Johor', N'Riverside', N'0700000004', 'P'),
    (N'H005', N'OFF PANEL HOSPITAL', N'5 Example Road', NULL, NULL, N'Johor', N'Elsewhere', NULL, 'P'), (N'H006', N'CLOSED HOSPITAL', NULL, NULL, NULL, N'Johor', N'Elsewhere', NULL, 'T'), (N'H007', N'NON-PANEL HOSPITAL', NULL, NULL, NULL, NULL, NULL, NULL, 'P');
INSERT dbo.PanelHospitals VALUES ('ZZ - PANEL', N'H001', N'ZZ'), ('ZZ - PANEL', N'H002', N'ZZ'), ('ZZ - PANEL', N'H003', N'ZZ'), ('ZZ - PANEL', N'H004', N'ZZ'), ('ZZ - PANEL', N'H006', N'ZZ'), ('ZZ - PANEL', N'H007', N'ZZ');
INSERT dbo.BNFSub VALUES (N'B01', N'Hospital Room & Board', N'Room'), (N'B02', N'Intensive Care Unit', N'Room'), (N'B03', N'Hospital Supplies & Services', N'Services'), (N'B04', N'Operating Theatre', N'Surgical'), (N'B05', N'MRI / CT Scan', N'Diagnostic'),
    (N'B06', N'Pre-Hospitalisation Specialist', N'Diagnostic'), (N'B07', N'Pre-Hospital Diagnostic Tests', N'Diagnostic'), (N'B08', N'Surgical Fees', N'Surgical'), (N'B09', N'Anaesthetist Fees', N'Surgical'), (N'B10', N'In-Hospital Physician Visit', N'Physician'),
    (N'B11', N'Physician', N'Physician'), (N'B12', N'Post-Hospitalisation Treatment', N'Follow-up'), (N'B13', N'Second Opinion', N'Physician'), (N'B14', N'Emergency Accidental Outpatient', N'Outpatient'), (N'B15', N'Ambulance Fees', N'Services'),
    (N'B16', N'Outpatient Kidney Dialysis', N'Outpatient'), (N'B17', N'Outpatient Cancer Treatment', N'Outpatient'), (N'B18', N'Organ Transplant', N'Surgical'), (N'B19', N'Government Service Tax', N'Tax'), (N'B20', N'Guardian Allowance', N'Room'),
    (N'B21', N'Medical Report Fee', N'Services'), (N'B22', N'Telephone', N'Others'), (N'B23', N'Admission Kit', N'Others'), (N'B24', N'Home Nursing Care', N'Follow-up'), (N'B25', N'Others', N'Others');
INSERT dbo.BNF
SELECT c, d, 'I', 'F', 'SP1', n, a, p, e FROM (VALUES
    (N'01', N'Hospital Room & Board', 120, N'250', NULL, CAST('20200101' AS datetime)), (N'02', N'Intensive Care Unit', 60, N'As Charged', NULL, '20200101'), (N'03', N'Hospital Supplies & Services', NULL, N'As Charged', NULL, '20200101'),
    (N'04', N'Surgical Fees', NULL, N'As Charged', NULL, '20200101'), (N'05', N'Pre-Hospital Diagnostic Tests', 60, N'As Charged', NULL, '20200101'), (N'06', N'Post-Hospitalisation Treatment', 90, N'As Charged', NULL, '20200101'),
    (N'07', N'Maternity', NULL, NULL, N'7,500', '20200101'), (N'08', N'Ambulance Fees', NULL, N'As Charged', NULL, '20200101'), (N'01', N'Hospital Room & Board', 100, N'150', NULL, '20150101')) v (c, d, n, a, p, e);

INSERT dbo.CAS (CASNumber, MBMNumber, MBMPatientCovID, CASStatus, CASDateAdmitted, CASDischargeDate, CaseRegDate, CASHOSCode, CASClaimability, CASStayType, CASPAYType, CASPending) VALUES
    (N'ZZ00000602', N'ZZ2600204518', '01', 'O', @t - 7, @t - 6, @t - 6, N'H002', 'NN', 'I', 'C', 'Y'), (N'ZZ00000533', N'ZZ2600204518', '02', 'O', @t - 9, @t - 9, @t - 9, N'H003', 'AA', 'O', 'R', NULL),
    (N'ZZ00000418', N'ZZ2600204518', '01', 'C', @t - 57, @t - 54, @t - 60, N'H004', 'AA', 'I', 'C', NULL), (N'ZZ00000377', N'ZZ2600204518', '00', 'C', @t - 40, @t - 39, @t - 40, N'H001', 'AA', 'I', 'C', NULL),
    (N'ZZ00000198', N'ZZ2600204518', '00', 'C', @t - 115, @t - 115, @t - 113, N'H002', 'RR', 'I', 'C', NULL), (N'ZZ00000077', N'ZZ2600204518', '02', 'C', @t - 138, @t - 136, @t - 138, N'H003', 'AA', 'I', 'C', NULL),
    (N'ZZ00000031', N'ZZ2600204518', '04', 'C', @t - 290, @t - 289, @t - 290, N'H001', 'AA', 'I', 'C', NULL), (N'ZZ00000999', N'ZZ2600204518', '00', 'D', @t - 5, @t - 5, @t - 5, N'H001', 'AA', 'I', 'C', NULL),
    (N'ZZ00000700', N'ZZ2600204518', '03', 'O', @t + 12, NULL, @t - 1, N'H003', 'AA', 'I', 'C', NULL), (N'YY00000501', N'YY2600000777', '00', 'C', @t - 30, @t - 28, @t - 30, N'H005', 'AA', 'I', 'C', NULL);
INSERT dbo.CASRepudiation VALUES (N'ZZ00000198', N'Cosmetic procedures are excluded under the plan terms.', NULL, NULL, @t - 110);
INSERT HISWorkSheet.dbo.Claim (CASNumber, ClaimVersion, ClaimStatus, ClaimOpenDate, ClaimCloseDate, CLMTotalActual, CLMTotalApproved, CLMFinalApprove, CLMExcess, CLMCoPayRB, CLMPayableByMedix2H, CLMPayableByMedix2M, CLMWSStatus, BordxRefNo) VALUES
    (N'ZZ00000418', 1, 'C', @t - 45, @t - 44, 6850, 6700, 6400, 150, 300, 6400, 0, 'AC', NULL), (N'ZZ00000377', 1, 'C', @t - 30, @t - 28, 1100, 1100, 1100, 0, 0, 1100, 0, 'AC', NULL),
    (N'ZZ00000377', 2, 'O', @t - 2, NULL, 500, 0, 0, 0, 0, 0, 0, NULL, NULL), (N'ZZ00000077', 1, 'C', @t - 130, @t - 128, 3500, 3200, 3200, 300, 0, 3200, 0, 'AC', NULL),
    (N'ZZ00000077', 2, 'C', @t - 120, @t - 119, 400, 400, 400, 0, 0, 0, 400, 'AC', NULL), (N'ZZ00000077', 3, 'C', @t - 119, @t - 118, 9999, 9999, 9999, 0, 0, 9999, 0, 'XR', NULL),
    (N'ZZ00000031', 1, 'C', @t - 280, @t - 278, 1400, 1400, 1400, 0, 0, 1400, 0, 'AC', NULL), (N'ZZ00000533', 1, 'O', @t - 5, NULL, 240, 240, 240, 0, 0, 0, 240, NULL, NULL), (N'YY00000501', 1, 'C', @t - 20, @t - 19, 7500, 7500, 7500, 0, 0, 7500, 0, 'AC', NULL);
INSERT HISWorkSheet.dbo.ClaimActual (CASNumber, CLMVersion, CLMBoardAmt, CLMServices, CLMSurgicalAmt, CLMPhone) VALUES
    (N'ZZ00000418', 1, N'1,650.00', N'1,150.00', N'3,900.00', N'150.00'), (N'ZZ00000377', 1, N'250', N'850', NULL, NULL), (N'ZZ00000077', 1, N'900', N'300', N'2300', NULL), (N'ZZ00000077', 2, NULL, N'400', NULL, NULL), (N'ZZ00000077', 3, N'9999', NULL, NULL, NULL),
    (N'ZZ00000031', 1, N'400', N'1000', NULL, NULL), (N'YY00000501', 1, N'7500', NULL, NULL, NULL);
INSERT HISWorkSheet.dbo.ClaimApprove (CASNumber, CLMVersion, CLMBoardAmt, CLMServices, CLMSurgicalAmt, CLMPhone) VALUES
    (N'ZZ00000418', 1, N'1,650.00', N'1,150.00', N'3,900.00', N'0'), (N'ZZ00000377', 1, N'250', N'850', NULL, NULL), (N'ZZ00000077', 1, N'600', N'300', N'2300', NULL), (N'ZZ00000077', 2, NULL, N'400', NULL, NULL), (N'ZZ00000031', 1, N'400', N'1000', NULL, NULL), (N'YY00000501', 1, N'7500', NULL, NULL, NULL);
INSERT HISPayment.dbo.Payment2HOS VALUES (N'ZZ00000418', 1, @t - 30, 'F', 'A', 6400), (N'ZZ00000077', 1, @t - 100, 'F', 'A', 3200), (N'ZZ00000031', 1, @t - 260, 'F', 'A', 1400);
INSERT HISPayment.dbo.Payment2MBM VALUES (N'ZZ00000077', 2, @t - 95, 'F', 'A', 400);
INSERT HISMaintenance.dbo.CASLG VALUES (N'ZZ00000418', 1, @t - 60, 7000, N'STAFF1', N'internal remark', 'L', N'Admission', 'C'), (N'ZZ00000418', 2, @t - 54, 6850, N'STAFF1', N'internal remark', 'L', N'Discharge', 'O'),
    (N'ZZ00000700', 1, @t - 1, 4200, N'STAFF1', NULL, 'L', N'Admission', ''), (N'YY00000501', 1, @t - 30, 8000, N'STAFF1', NULL, 'L', N'Admission', '');
GO
SET NOEXEC OFF;
GO
