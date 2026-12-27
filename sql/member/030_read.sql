SET QUOTED_IDENTIFIER, ANSI_NULLS ON;
GO
-- Member portal: what a member reads. Every procedure takes the member number, which the API gets from the signed token and never from
-- the caller, and returns that membership's rows only.

-- The principal's membership with its state today. A cancelled ('C') membership that has not started and has no cancel date counts as active, as
-- the desktop has it.
CREATE OR ALTER FUNCTION memberportal.Membership (@memberNo nvarchar(15), @today date)
RETURNS TABLE
AS
RETURN
(
    SELECT m.MBMNumber, m.MBMPolicyNo, m.MBMName, m.MBMDOB, m.MBMSex, m.PAYCode, m.INSCode, m.PLNCode, m.HLTCode, m.MBMMemberType,
        m.MBMPayorEffDate, m.MBMPayorExpDate, m.MBMAvailableLimit, t.MBMCancelDate, o.MBMGroupCompany, o.MBMFirstJoinedDate,
        CASE WHEN RTRIM(m.MBMStatus) = N'S' THEN 'Suspended'
             WHEN RTRIM(m.MBMStatus) = N'C' AND NOT (m.MBMPayorEffDate > @today AND t.MBMCancelDate IS NULL) THEN 'Ended'
             WHEN m.MBMPayorExpDate < @today THEN 'Ended'
             WHEN m.MBMPayorEffDate > @today THEN 'NotStarted'
             ELSE 'Active' END AS State,
        lim.AnnLimit, lim.SuppLimit, RTRIM(lim.SuppLimitStatus) AS SuppLimitStatus,
        p.PLNDescription, p.ProductName, p.PLNRBType, p.AnnLmtIND
    FROM dbo.MBM m
    LEFT JOIN dbo.MBMTwo t ON t.MBMNumber = m.MBMNumber
    LEFT JOIN dbo.MBMOthers o ON o.MBMNumber = m.MBMNumber
    OUTER APPLY (SELECT TOP (1) a.AnnLimit, a.SuppLimit, a.SuppLimitStatus FROM dbo.AnnualLimit a
                 WHERE a.PLNCode = m.PLNCode AND a.INSCode = m.INSCode AND a.HLTCode = m.HLTCode AND a.AnnualEffDate <= m.MBMPayorEffDate
                 ORDER BY a.AnnualEffDate DESC) lim
    OUTER APPLY (SELECT TOP (1) q.PLNDescription, q.ProductName, q.PLNRBType, q.AnnLmtIND FROM dbo.PLN q
                 WHERE q.PLNCode = m.PLNCode AND q.HLTCode = m.HLTCode AND (q.HLTCode = N'S' OR q.PAYCode = m.PAYCode)
                 ORDER BY CASE WHEN q.PAYCode = m.PAYCode THEN 0 ELSE 1 END, q.PLNEffDate DESC) p
    WHERE m.MBMNumber = @memberNo AND RTRIM(ISNULL(m.MBMDataStatus, N'A')) <> N'D' AND RTRIM(ISNULL(m.MBMStatus, N'')) <> N'D'
)
GO

-- Everyone on the membership: cover 00 is the principal. The limit left follows the worksheet's balance limit rule: a dependant of a "Q" member has
-- the limit of cover 01 with supplementary limit type B, their own with type C, and shares the principal's otherwise.
CREATE OR ALTER FUNCTION memberportal.People (@memberNo nvarchar(15), @today date)
RETURNS TABLE
AS
RETURN
(
    SELECT CAST(N'00' AS nvarchar(5)) AS CoverId, RTRIM(m.MBMName) AS Name, N'Principal member' AS Relationship, m.MBMDOB AS DateOfBirth, RTRIM(m.MBMSex) AS Sex,
        ISNULL(m.MBMFirstJoinedDate, m.MBMPayorEffDate) AS CoveredSince, m.MBMPayorExpDate AS CoverEnds,
        CASE WHEN m.State = 'Ended' THEN ISNULL(m.MBMCancelDate, m.MBMPayorExpDate) END AS EndedOn, m.State,
        CASE WHEN RTRIM(ISNULL(m.AnnLmtIND, N'')) = N'N' THEN NULL ELSE m.AnnLimit END AS AnnualLimit,
        CASE WHEN RTRIM(ISNULL(m.AnnLmtIND, N'')) = N'N' THEN NULL ELSE m.MBMAvailableLimit END AS LimitLeft, CAST(0 AS bit) AS SharesLimit
    FROM memberportal.Membership(@memberNo, @today) m
    UNION ALL
    SELECT RTRIM(c.MBMCCoverID), RTRIM(c.MBMCName), ISNULL(RTRIM(r.RELDescription), N'Dependant'), c.MBMCDOB, RTRIM(c.MBMCSex),
        COALESCE(c.MBMCDateJoin, c.MBMCEffDate, m.MBMPayorEffDate), COALESCE(c.MBMCExpDate, m.MBMPayorExpDate),
        CASE WHEN s.State = 'Ended' THEN COALESCE(c.MBMCCancelDate, m.MBMCancelDate, c.MBMCExpDate, m.MBMPayorExpDate) END, s.State,
        CASE WHEN RTRIM(ISNULL(m.AnnLmtIND, N'')) = N'N' THEN NULL WHEN s.OwnLimit = 1 THEN m.SuppLimit ELSE m.AnnLimit END,
        CASE WHEN RTRIM(ISNULL(m.AnnLmtIND, N'')) = N'N' THEN NULL
             WHEN s.OwnLimit = 1 AND m.SuppLimitStatus = 'B' THEN (SELECT TOP (1) f.MBMCAvailableLimit FROM dbo.MBMCoveredPersons f WHERE f.MBMCNumber = m.MBMNumber AND f.MBMCCoverID = N'01')
             WHEN s.OwnLimit = 1 THEN c.MBMCAvailableLimit ELSE m.MBMAvailableLimit END,
        CAST(CASE WHEN s.OwnLimit = 1 AND m.SuppLimitStatus = 'C' THEN 0 ELSE 1 END AS bit)
    FROM memberportal.Membership(@memberNo, @today) m
    JOIN dbo.MBMCoveredPersons c ON c.MBMCNumber = m.MBMNumber AND RTRIM(c.MBMCCoverID) <> N'00'
    LEFT JOIN dbo.REL r ON r.RELCode = c.MBMCRELCode
    CROSS APPLY (SELECT
        CASE WHEN RTRIM(m.MBMMemberType) = N'Q' AND m.SuppLimitStatus IN ('B', 'C') THEN 1 ELSE 0 END AS OwnLimit,
        CASE WHEN m.State = 'Ended' OR RTRIM(c.MBMCStatus) IN ('C', 'D') OR c.MBMCCancelDate <= @today OR c.MBMCExpDate < @today THEN 'Ended'
             WHEN m.State = 'Suspended' OR RTRIM(c.MBMCStatus) = 'S' THEN 'Suspended'
             WHEN m.State = 'NotStarted' OR c.MBMCEffDate > @today THEN 'NotStarted' ELSE 'Active' END AS State) s
)
GO

-- The membership and everyone on it.
CREATE OR ALTER PROCEDURE memberportal.Me_Overview
    @memberNo nvarchar(15), @today date
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(m.MBMNumber) AS MemberNo, RTRIM(m.MBMPolicyNo) AS PolicyNo, RTRIM(m.MBMName) AS Name, m.State, m.MBMPayorEffDate AS StartDate, m.MBMPayorExpDate AS EndDate,
        COALESCE(NULLIF(RTRIM(m.ProductName), N''), NULLIF(RTRIM(m.PLNDescription), N''), RTRIM(m.PLNCode)) AS PlanName, RTRIM(m.PLNCode) AS PlanCode,
        NULLIF(RTRIM(m.PLNRBType), N'') AS RoomType, NULLIF(RTRIM(m.MBMGroupCompany), N'') AS GroupCompany, RTRIM(y.PAYCompanyName) AS Payor,
        CAST(CASE WHEN RTRIM(ISNULL(y.PAYChkHosp, N'')) = N'Y' THEN 1 ELSE 0 END AS bit) AS PanelOnly
    FROM memberportal.Membership(@memberNo, @today) m
    OUTER APPLY (SELECT TOP (1) q.PAYCompanyName, q.PAYChkHosp FROM dbo.PAY q WHERE q.PAYCode = m.PAYCode ORDER BY CASE WHEN q.HLTCode = m.HLTCode THEN 0 ELSE 1 END) y;

    SELECT CoverId, Name, Relationship, DateOfBirth, Sex, CoveredSince, CoverEnds, EndedOn, State, AnnualLimit, LimitLeft, SharesLimit
    FROM memberportal.People(@memberNo, @today) ORDER BY CoverId;
END
GO

-- The benefit schedule in force when the policy year began (same rule as genisis.Enquiry_Benefits).
CREATE OR ALTER PROCEDURE memberportal.Me_Benefits
    @memberNo nvarchar(15), @today date
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(b.BNFCode) AS Code, RTRIM(b.BNFdescription) AS Name, NULLIF(b.BNFNoOfDays, 0) AS Days,
        NULLIF(LTRIM(RTRIM(b.BNFClaimAbleAmount)), N'') AS Amount, NULLIF(LTRIM(RTRIM(b.BNFRMPerDis)), N'') AS PerDisability
    FROM memberportal.Membership(@memberNo, @today) m
    CROSS APPLY (SELECT MAX(v.BNFEffDate) AS EffDate FROM dbo.VIEW_BNF v
                 WHERE v.PLNCode = m.PLNCode AND v.HLTCode = m.HLTCode AND v.INSCode = m.INSCode AND v.BNFEffDate <= m.MBMPayorEffDate) d
    JOIN dbo.VIEW_BNF b ON b.PLNCode = m.PLNCode AND b.HLTCode = m.HLTCode AND b.INSCode = m.INSCode AND b.BNFEffDate = d.EffDate
    ORDER BY b.BNFCode;
END
GO

-- The hospitals a member can use: panel hospitals of the payor when the payor checks the panel (PAYChkHosp = Y), every active hospital otherwise. AX has
-- several panels, chosen by policy number (as genisis.CaseReg_HospitalCheck). The placeholder entries of the hospital list are left out.
CREATE OR ALTER FUNCTION memberportal.Hospitals (@memberNo nvarchar(15), @today date)
RETURNS TABLE
AS
RETURN
(
    SELECT RTRIM(h.HOSCode) AS Code, RTRIM(h.HOSName) AS Name, NULLIF(RTRIM(h.HOSTown), N'') AS Town, NULLIF(RTRIM(h.HOSState), N'') AS State,
        NULLIF(RTRIM(h.HOSTelNo), N'') AS Phone,
        NULLIF(LTRIM(RTRIM(ISNULL(RTRIM(h.HOSAdd1), N'') + N' ' + ISNULL(RTRIM(h.HOSAdd2), N'') + N' ' + ISNULL(RTRIM(h.HOSAdd3), N''))), N'') AS Address
    FROM dbo.HOS h
    CROSS JOIN memberportal.Membership(@memberNo, @today) m
    OUTER APPLY (SELECT TOP (1) q.PAYChkHosp FROM dbo.PAY q WHERE q.PAYCode = m.PAYCode ORDER BY CASE WHEN q.HLTCode = m.HLTCode THEN 0 ELSE 1 END) y
    WHERE RTRIM(h.HOSStatus) = 'P'
      AND RTRIM(h.HOSName) NOT IN (N'DENTAL CLINIC', N'DIALYSIS CENTRE', N'FOREIGN HOSPITAL', N'GENERAL PRACTITIONER', N'GOVERNMENT HOSPITAL', N'NON-PANEL HOSPITAL', N'SPECIALIST CLINIC')
      AND (RTRIM(ISNULL(y.PAYChkHosp, N'')) <> N'Y'
           OR EXISTS (SELECT 1 FROM dbo.PanelHospitals p WHERE p.HOSCode = h.HOSCode AND p.PayCode = m.PAYCode
                      AND (m.PAYCode <> 'AX' OR p.HosPanelCode = CASE WHEN m.MBMPolicyNo = N'03215666' THEN N'AX - AXA AFFIN STAFF (NON-EXECUTIVE)'
                                                                       WHEN m.MBMPolicyNo IN (N'03215814', N'03215886') THEN N'AX - SPNB'
                                                                       WHEN m.MBMPolicyNo = N'03312049' THEN N'AX - EMBASSY OF LIBYA (STAFF&MT)'
                                                                       ELSE N'AX - AXA AFFIN' END)))
)
GO

CREATE OR ALTER PROCEDURE memberportal.Me_Hospitals
    @memberNo nvarchar(15), @today date
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Code, Name, Town, State, Phone, Address FROM memberportal.Hospitals(@memberNo, @today) ORDER BY Name, Code;
END
GO

-- The latest guarantee letter issued on a case, an open one first. The number is the one printed on the letter.
CREATE OR ALTER FUNCTION memberportal.IssuedLetter (@caseNo nvarchar(15))
RETURNS TABLE
AS
RETURN
(
    SELECT TOP (1) CAST(ISNULL(NULLIF(RTRIM(g.LGStatus), ''), 'L') + RTRIM(g.CASENo) + '-' + CAST(CAST(g.LGNo AS int) AS varchar(10)) AS nvarchar(40)) AS LetterNo,
        g.LGDate AS IssuedOn, NULLIF(g.LGAmt, 0) AS Amount, NULLIF(RTRIM(g.LGPurpose), '') AS Purpose,
        CAST(CASE WHEN RTRIM(ISNULL(g.LGIndicator, '')) = 'C' THEN 1 ELSE 0 END AS bit) AS Closed
    FROM genisis.Maint_CASLG g WHERE g.CASENo = @caseNo
    ORDER BY CASE WHEN RTRIM(ISNULL(g.LGIndicator, '')) = 'C' THEN 1 ELSE 0 END, g.LGNo DESC
)
GO

-- Claims: the cases of the membership, newest first, or the one asked for. Amounts are the sums of the case's finished worksheet versions (ClaimStatus C,
-- not void) and are NULL until the first is finished: a worksheet in progress is not a decision. Status, in this order:
--   Rejected        claimability is one of the rejected codes
--   Cancelled       claimability CC
--   InfoNeeded      the case waits for documents (CASPending) and no worksheet is finished
--   InReview        nothing finished yet
--   Paid            every finished version is paid in full (needs the payment database; without it a claim stays Approved)
--   PartlyApproved  less than the bill was approved
--   Approved        otherwise; NotCovered when the finished worksheets approve nothing
CREATE OR ALTER PROCEDURE memberportal.Me_Claims
    @memberNo nvarchar(15), @caseNo nvarchar(15) = NULL, @max int = 500
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (@max) c.CASNumber, RTRIM(c.MBMPatientCovID) AS CoverId, c.CASDateAdmitted, c.CASDischargeDate, c.CaseRegDate, RTRIM(c.CASHOSCode) AS HosCode,
        RTRIM(c.CASStayType) AS StayType, RTRIM(c.CASPAYType) AS PayType, RTRIM(c.CASClaimability) AS Claimability, RTRIM(ISNULL(c.CASPending, '')) AS Pending
    INTO #cases
    FROM dbo.CAS c
    WHERE c.MBMNumber = @memberNo AND (@caseNo IS NULL OR c.CASNumber = @caseNo) AND RTRIM(ISNULL(c.CASStatus, '')) <> 'D'
    ORDER BY COALESCE(c.CASDateAdmitted, c.CaseRegDate) DESC, c.CASNumber DESC;

    SELECT w.CASNumber, w.ClaimVersion, w.ClaimCloseDate, ISNULL(w.CLMTotalActual, 0) AS Billed, ISNULL(w.CLMFinalApprove, 0) AS Approved, ISNULL(w.CLMCoPayRB, 0) AS CoPay,
        ISNULL(w.CLMPayableByMedix2H, 0) AS ToHospital, ISNULL(w.CLMPayableByMedix2M, 0) AS ToMember, CAST(NULL AS datetime) AS PaidOn, CAST(0 AS bit) AS Paid
    INTO #versions
    FROM #cases c JOIN genisis.WS_Claim w ON w.CASNumber = c.CASNumber
    WHERE RTRIM(w.ClaimStatus) = 'C' AND RTRIM(ISNULL(w.CLMWSStatus, '')) <> 'XR' AND RTRIM(ISNULL(w.BordxRefNo, '')) <> 'VOID';

    IF OBJECT_ID(N'genisis.Pay_Payment2HOS', N'SN') IS NOT NULL AND OBJECT_ID(N'genisis.Pay_Payment2MBM', N'SN') IS NOT NULL
        UPDATE v SET Paid = 1, PaidOn = CASE WHEN ISNULL(m.PaidOn, '19000101') > ISNULL(h.PaidOn, '19000101') THEN m.PaidOn ELSE h.PaidOn END
        FROM #versions v
        OUTER APPLY (SELECT MAX(p.PVHOSDate) AS PaidOn FROM genisis.Pay_Payment2HOS p
                     WHERE p.CASNumber = v.CASNumber AND p.ClaimVersion = v.ClaimVersion AND RTRIM(p.PVPayHOSStatus) = 'F' AND RTRIM(ISNULL(p.PVStatus, 'A')) NOT IN ('C', 'E')) h
        OUTER APPLY (SELECT MAX(p.PVDate) AS PaidOn FROM genisis.Pay_Payment2MBM p
                     WHERE p.CASNumber = v.CASNumber AND p.ClaimVersion = v.ClaimVersion AND RTRIM(p.PVPayMBMStatus) = 'F' AND RTRIM(ISNULL(p.PVStatus, 'A')) NOT IN ('C', 'E')) m
        WHERE (v.ToHospital <= 0 OR h.PaidOn IS NOT NULL) AND (v.ToMember <= 0 OR m.PaidOn IS NOT NULL) AND (v.ToHospital > 0 OR v.ToMember > 0);

    SELECT RTRIM(c.CASNumber) AS ClaimNo, c.CoverId,
        CASE WHEN c.CoverId = '00' THEN RTRIM(mb.MBMName) ELSE RTRIM(cp.MBMCName) END AS Patient,
        CASE WHEN c.StayType = 'O' THEN 'Outpatient' WHEN c.StayType = 'F' THEN 'FollowUp' WHEN c.StayType = 'P' THEN 'PreHospitalisation' ELSE 'Inpatient' END AS Type,
        CASE WHEN c.PayType = 'R' OR c.Claimability = 'PP' THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS Reimbursement,
        RTRIM(h.HOSName) AS Hospital, COALESCE(c.CASDateAdmitted, c.CaseRegDate) AS ServiceDate, c.CASDischargeDate AS Discharged, c.CaseRegDate AS Registered,
        f.Billed, f.Approved, CASE WHEN f.CoPay > f.Billed - f.Approved THEN CASE WHEN f.Billed > f.Approved THEN f.Billed - f.Approved ELSE 0 END ELSE f.CoPay END AS CoPay,
        f.DecidedOn, CASE WHEN f.Versions = f.PaidVersions THEN f.PaidOn END AS PaidOn,
        CASE WHEN c.Claimability IN ('RR', 'NR', 'PR', 'AR', 'BR', 'ER') THEN 'Rejected'
             WHEN c.Claimability = 'CC' THEN 'Cancelled'
             WHEN f.Versions IS NULL AND c.Pending = 'Y' THEN 'InfoNeeded'
             WHEN f.Versions IS NULL THEN 'InReview'
             WHEN f.Approved <= 0 THEN 'NotCovered'
             WHEN f.Versions = f.PaidVersions THEN 'Paid'
             WHEN f.Approved < f.Billed THEN 'PartlyApproved'
             ELSE 'Approved' END AS Status,
        CASE WHEN c.Claimability IN ('RR', 'NR', 'PR', 'AR', 'BR', 'ER') THEN NULLIF(LTRIM(RTRIM(rp.CASREPReasons1)), N'') END AS Note,
        rp.CASREPDate AS RejectedOn, l.LetterNo
    FROM #cases c
    LEFT JOIN dbo.MBM mb ON mb.MBMNumber = @memberNo
    LEFT JOIN dbo.MBMCoveredPersons cp ON cp.MBMCNumber = @memberNo AND cp.MBMCCoverID = c.CoverId
    LEFT JOIN dbo.HOS h ON h.HOSCode = c.HosCode
    OUTER APPLY (SELECT TOP (1) r.CASREPReasons1, r.CASREPDate FROM dbo.CASRepudiation r WHERE r.CASNumber = c.CASNumber) rp
    OUTER APPLY (SELECT SUM(v.Billed) AS Billed, SUM(v.Approved) AS Approved, SUM(v.CoPay) AS CoPay, MAX(v.ClaimCloseDate) AS DecidedOn, NULLIF(COUNT(*), 0) AS Versions,
                    SUM(CASE WHEN v.Paid = 1 THEN 1 ELSE 0 END) AS PaidVersions, MAX(v.PaidOn) AS PaidOn FROM #versions v WHERE v.CASNumber = c.CASNumber) f
    OUTER APPLY memberportal.IssuedLetter(c.CASNumber) l
    ORDER BY COALESCE(c.CASDateAdmitted, c.CaseRegDate) DESC, c.CASNumber DESC;
END
GO

-- The bill of one claim by benefit: the finished worksheet versions added up. The slots and names are those of genisis.WorksheetEnquiry_Benefits.
CREATE OR ALTER PROCEDURE memberportal.Me_ClaimItems
    @memberNo nvarchar(15), @caseNo nvarchar(15)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT w.ClaimVersion INTO #v
    FROM dbo.CAS c JOIN genisis.WS_Claim w ON w.CASNumber = c.CASNumber
    WHERE c.CASNumber = @caseNo AND c.MBMNumber = @memberNo AND RTRIM(ISNULL(c.CASStatus, '')) <> 'D'
      AND RTRIM(w.ClaimStatus) = 'C' AND RTRIM(ISNULL(w.CLMWSStatus, '')) <> 'XR' AND RTRIM(ISNULL(w.BordxRefNo, '')) <> 'VOID';

    WITH act AS (
        SELECT v.Slot, SUM(genisis.Worksheet_Amount(v.Amt)) AS Amt
        FROM genisis.WS_ClaimActual a
        CROSS APPLY (VALUES
            (1, a.CLMBoardAmt), (2, a.CLMICUAmt), (3, a.CLMServices), (4, a.CLMTheatre), (5, a.CLMMRI), (6, a.CLMPreHSAmt), (7, a.CLMPreHosp), (8, a.CLMSurgicalAmt),
            (9, a.CLMAna), (10, a.CLMNSPreHos), (11, a.CLMPhysician), (12, a.CLMPost), (13, a.CLMMPreHSAmt), (14, a.CLMAccPostAmt), (15, a.CLMAmbulance),
            (16, a.CLMOutpatient), (17, a.CLMMonthly), (18, a.CLMOrgan), (19, a.CLMTax), (20, a.CLMGuardianAmt), (21, a.CLMMedical), (22, a.CLMPhone), (23, a.CLMAdmin),
            (24, a.CLMHomeNCAmt), (25, a.CLMOthers1), (26, a.CLMOthersNotCoPay), (27, a.CLMBoardTaxAmt), (28, a.CLMICUTaxAmt), (29, a.CLMLodgerTaxAmt)) v(Slot, Amt)
        WHERE a.CASNumber = @caseNo AND a.CLMVersion IN (SELECT ClaimVersion FROM #v) GROUP BY v.Slot
    ), app AS (
        SELECT v.Slot, SUM(genisis.Worksheet_Amount(v.Amt)) AS Amt
        FROM genisis.WS_ClaimApprove p
        CROSS APPLY (VALUES
            (1, p.CLMBoardAmt), (2, p.CLMICUAmt), (3, p.CLMServices), (4, p.CLMTheatre), (5, p.CLMMRI), (6, p.CLMPreHSAmt), (7, p.CLMPreHosp), (8, p.CLMSurgicalAmt),
            (9, p.CLMAna), (10, p.CLMNSPreHos), (11, p.CLMPhysician), (12, p.CLMPost), (13, p.CLMMPreHSAmt), (14, p.CLMAccPostAmt), (15, p.CLMAmbulance),
            (16, p.CLMOutpatient), (17, p.CLMMonthly), (18, p.CLMOrgan), (19, p.CLMTax), (20, p.CLMGuardianAmt), (21, p.CLMMedical), (22, p.CLMPhone), (23, p.CLMAdmin),
            (24, p.CLMHomeNCAmt), (25, p.CLMOthers1), (26, p.CLMOthersNotCoPay), (27, p.CLMBoardTaxAmt), (28, p.CLMICUTaxAmt), (29, p.CLMLodgerTaxAmt)) v(Slot, Amt)
        WHERE p.CASNumber = @caseNo AND p.CLMVersion IN (SELECT ClaimVersion FROM #v) GROUP BY v.Slot
    ), names AS (
        SELECT CAST(ROW_NUMBER() OVER (ORDER BY BNFSubCode) AS int) AS Slot, RTRIM(BNFSubName) AS Benefit FROM dbo.view_bnf_cat_subcat WHERE BNFSubCode NOT IN (N'GenSurgBen', N'ine001')
        UNION ALL SELECT 26, N'Others' UNION ALL SELECT 27, N'Service tax on room and board' UNION ALL SELECT 28, N'Service tax on intensive care' UNION ALL SELECT 29, N'Service tax on lodger'
    )
    SELECT ISNULL(n.Benefit, N'Other') AS Item, ISNULL(act.Amt, 0) AS Billed, ISNULL(app.Amt, 0) AS Approved
    FROM act FULL JOIN app ON app.Slot = act.Slot LEFT JOIN names n ON n.Slot = COALESCE(act.Slot, app.Slot)
    WHERE ISNULL(act.Amt, 0) <> 0 OR ISNULL(app.Amt, 0) <> 0
    ORDER BY COALESCE(act.Slot, app.Slot);
END
GO
