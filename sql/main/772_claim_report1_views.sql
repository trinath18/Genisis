-- Authorize Claims > Claim Tracking > Claim Report 1: what the lists read that the worksheet's views no longer give.
-- Reminder Report read dbo.VIEW_CLMReportClaim3, which no longer binds (it reads VIEW_CLMReportClaim.BordxStatus, a column that view lost); this is that view with the bordx status
-- taken from the bordx itself. The Duration lists (Cashless, Reimbursement) count the days to BordxPAYSentDate, which VIEW_NEWCLMReport never had; ClaimReport1_Sent adds it from the bordx.
CREATE OR ALTER VIEW genisis.ClaimReport1_Reminder
AS
SELECT DISTINCT
    r.DOAYear, r.PLNProCat, r.MBMExpiredStatus, r.MBMFirstJoinedDate, r.DODYear, r.Relation, c.ClaimVersion, c.ClaimStatus, c.BordxRefNo, c.BordxDate, b.BordxStatus, c.CLMBTBGAmt,
    c.ClaimOpenDate, c.CLMTotalApproved, c.CLMTotalActual, r.MBMNumber, r.MBMPatientCovID, r.CASStatus, r.PatientName, r.AdultChild, r.Sex, r.DOB, r.Ageband, r.CASDischargeDate,
    r.CaseRegDate, r.CASAdmissionReason, r.CASDateAdmitted, r.PayTypeCode, r.ClaimNatureCode, r.AttendDoctor, r.CASClaimability, r.MBMCMemberType, r.MBMCName, r.MBMCDOB, r.MBMCSex,
    r.MBMCAdultChild, r.MBMCAgeband, r.MBMCRELCode, r.MBMPolicyNo, r.MBMName, r.MBMDOB, r.BRNCode, r.RACCode, r.MBMSex, r.MBMAdultChild, r.MBMPayorEffDate, r.MBMPayorExpDate,
    r.AGECode, r.INSCode, r.PLNCode, r.MBMRenewFlag, r.STACode, r.MBMMemberType, r.HLTCode, r.MBMTakeover, r.MBMPolicyYear, r.MBMDataStatus, r.MBMStatus, r.RELCode,
    r.MBMGroupCompany, r.RepCatDescription, r.RepCatCode, r.RepDescription, r.MBMPremium, r.PAYCode, r.ModalityCode, r.ICDDescription, r.MBMIcBcPp, c.CLMBordxWSStatus,
    c.CLMBordxWSASCII, r.MBMPOLSubNo1, r.MBMPOLSubNo2, c.CLMPending, r.CASPending, r.CASUDReasons1, r.FinalDiag, r.FinalDiag2, r.FinalDiag3, r.ICNo, r.MBMAgentCode, r.HOSName,
    r.CASPAYType, r.CASStayType, r.FirstDiag, r.CASReserveAmount, c.CLMPayableByMedix2M, c.CLMPayableByMedix2H, r.NoofDay, c.CLMRecoveryPaidByM, r.HOSGrpName, r.MBMBasicPrem,
    r.RepCode, r.ICDDescription1, c.RecoveryAmt, r.PLNInd, i.INVPayTo, r.MBMBTBG, p.PAYCompanyName, c.CLMCashType,
    CASE i.INVPayTo WHEN 'H' THEN c.CLMPayableByMedix2H ELSE c.CLMPayableByMedix2M END AS TotalBTBGAmount, m.CASNumber, m.REMNumber, m.REMDate, m.REMVersion, o.CASTokenDate,
    o.CASDPOC
FROM genisis.WS_ClaimInvoice i
RIGHT OUTER JOIN genisis.WS_ClmRpt1Claim c
    LEFT OUTER JOIN genisis.WS_ClaimOthersTwo o ON c.CASNumber = o.CASNumber AND c.ClaimVersion = o.ClaimVersion
    ON i.CASNumber = c.CASNumber AND i.INVWSversion = c.ClaimVersion
LEFT OUTER JOIN genisis.WS_ClmReminder m
    LEFT OUTER JOIN dbo.PAY p
        INNER JOIN genisis.WS_ClaimReportCas r ON p.PAYCode = r.PAYCode
    ON m.CASNumber = r.CASNumber
    ON c.CASNumber = r.CASNumber
LEFT OUTER JOIN genisis.WS_Bordx b ON b.BordxRefNo = c.BordxRefNo;
GO

CREATE OR ALTER VIEW genisis.ClaimReport1_Sent
AS
SELECT r.*, b.BordxPAYSentDate
FROM genisis.WS_ClaimReport r
LEFT OUTER JOIN genisis.WS_Bordx b ON b.BordxRefNo = r.BordxRefNo;
GO
