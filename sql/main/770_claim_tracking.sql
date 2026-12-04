-- Authorize Claims > Claim Tracking: Claim Report 1 to 4 (legacy FrmClaimRpt, FrmClaimRpt2, FrmClaimRpt3, FrmClaimRpt4 and their Jupiter copies FrmClaimRptNep..Nep4, the same forms pointed at the
-- other server). Each form built a WHERE fragment as text (SearchRecords) and sent it with a case number to a procedure of the worksheet database (ClaimReport1 .. ClaimReport4), which glued it to the select of
-- the case. Here the criteria are one XML document (<c><name>value</name>...</c>, camelCase names, a missing or empty element is no criterion), read with typed values and quoted in one place
-- (genisis.ClaimTrack_Where, using genisis.DcuQuote of 620_), and genisis.ClaimTrack_Run runs the select of a form's case (copied from the legacy procedure; the views are reached through synonyms).
-- The API sends only the criteria the chosen form and report have (the views do not all have the same columns).

-- SearchRecords: the WHERE fragment of the criteria. Dates are yyyy-mm-dd and are written as yyyymmdd; day counts are read as integers; every text goes through genisis.DcuQuote.
CREATE OR ALTER FUNCTION genisis.ClaimTrack_Where (@c xml)
RETURNS nvarchar(max)
AS
BEGIN
    DECLARE @w nvarchar(max) = N'', @v nvarchar(4000), @v2 nvarchar(4000), @i int;

    -- a value equal to the box
    SELECT @w += N' AND ' + m.col + N' = ' + genisis.DcuQuote(x.val)
    FROM (VALUES (N'healthType', N'HLTCode'), (N'insType', N'INSCode'), (N'dataStatus', N'MBMDataStatus'), (N'policyStatus', N'MBMStatus'), (N'expired', N'MBMExpiredStatus'),
                 (N'payor', N'PAYCode'), (N'groupCompany', N'MBMGroupCompany'), (N'hospital', N'HOSName'), (N'hospitalGroup', N'HOSGRPName'), (N'stayType', N'CASStayType'),
                 (N'cashType', N'CASPayType'), (N'payTo', N'INVPayTo'),
                 -- Claim Report 1
                 (N'race', N'RACCode'), (N'sex', N'Sex'), (N'relation', N'Relation'), (N'state', N'STACode'), (N'takeOver', N'MBMTakeOver'), (N'branch', N'BRNCode'), (N'proCat', N'PLNProCat'),
                 (N'clmCashType', N'CLMCashType'), (N'claimPendingCode', N'CLMPending'), (N'doaYear', N'DOAYear'), (N'dodYear', N'DODYear')) m (k, col)
    CROSS APPLY (SELECT NULLIF(LTRIM(RTRIM(@c.value('(/c/*[local-name() = sql:column("m.k")])[1]', 'nvarchar(4000)'))), N'') AS val) x
    WHERE x.val IS NOT NULL;

    -- no payor chosen: the desktop left out the payors whose code starts with Z
    IF NULLIF(LTRIM(RTRIM(@c.value('(/c/payor)[1]', 'nvarchar(4000)'))), N'') IS NULL SET @w += N' AND Substring(PAYCode,1,1) <> ''Z''';

    -- a value containing the box
    SELECT @w += N' AND ' + m.col + N' like ' + genisis.DcuQuote(N'%' + x.val + N'%')
    FROM (VALUES (N'agentCode', N'MBMAgentCode'), (N'policyNo', N'MBMPolicyNo'), (N'doctor', N'AttendDoctor'), (N'patientName', N'PatientName')) m (k, col)
    CROSS APPLY (SELECT NULLIF(LTRIM(RTRIM(@c.value('(/c/*[local-name() = sql:column("m.k")])[1]', 'nvarchar(4000)'))), N'') AS val) x
    WHERE x.val IS NOT NULL;

    -- text ranges (xFrom, xTo)
    SELECT @w += CASE WHEN f.val IS NULL THEN N'' ELSE N' AND ' + m.col + N' >= ' + genisis.DcuQuote(f.val) END + CASE WHEN t.val IS NULL THEN N'' ELSE N' AND ' + m.col + N' <= ' + genisis.DcuQuote(t.val) END
    FROM (VALUES (N'firstDiag', N'FirstDiag'), (N'finalDiag', N'FinalDiag'), (N'repCat', N'RepCatCode'), (N'repCode', N'RepCode'), (N'claimNature', N'ClaimNatureCode'), (N'plan', N'PLNCode'),
                 (N'caseNo', N'CASNumber'), (N'memberNo', N'MBMNumber'), (N'bordxNo', N'BordxRefNo'),
                 (N'ageband', N'AGEBand'), (N'icNo', N'ICNo'), (N'mbmIc', N'MBMIcBcPp'), (N'policyRange', N'MBMPolicyNo'), (N'polYear', N'MBMPolicyYear'), (N'version', N'ClaimVersion')) m (k, col)
    CROSS APPLY (SELECT NULLIF(LTRIM(RTRIM(@c.value('(/c/*[local-name() = concat(sql:column("m.k"), "From")])[1]', 'nvarchar(4000)'))), N'') AS val) f
    CROSS APPLY (SELECT NULLIF(LTRIM(RTRIM(@c.value('(/c/*[local-name() = concat(sql:column("m.k"), "To")])[1]', 'nvarchar(4000)'))), N'') AS val) t
    WHERE f.val IS NOT NULL OR t.val IS NOT NULL;

    -- date ranges
    SELECT @w += CASE WHEN f.val IS NULL THEN N'' ELSE N' AND ' + m.col + N' >= ' + genisis.DcuQuote(CONVERT(nvarchar(8), f.val, 112)) END
               + CASE WHEN t.val IS NULL THEN N'' ELSE N' AND ' + m.col + N' <= ' + genisis.DcuQuote(CONVERT(nvarchar(8), t.val, 112)) END
    FROM (VALUES (N'doa', N'CASDateAdmitted'), (N'dod', N'CASDischargeDate'), (N'dor', N'CaseRegDate'), (N'payorEff', N'MBMPayorEffDate'), (N'payorExp', N'MBMPayorExpDate'),
                 (N'join', N'MBMFirstJoinedDate'), (N'dob', N'DOB'), (N'bordxDate', N'BordxDate'), (N'dow', N'ClaimOpenDate')) m (k, col)
    CROSS APPLY (SELECT @c.value('(/c/*[local-name() = concat(sql:column("m.k"), "From")])[1]', 'date') AS val) f
    CROSS APPLY (SELECT @c.value('(/c/*[local-name() = concat(sql:column("m.k"), "To")])[1]', 'date') AS val) t
    WHERE f.val IS NOT NULL OR t.val IS NOT NULL;

    -- ranges of days between two dates (the columns the views compute)
    SELECT @w += CASE WHEN f.val IS NULL THEN N'' ELSE N' AND ' + m.col + N' >= ' + CONVERT(nvarchar(11), f.val) END + CASE WHEN t.val IS NULL THEN N'' ELSE N' AND ' + m.col + N' <= ' + CONVERT(nvarchar(11), t.val) END
    FROM (VALUES (N'dayInsured', N'DayInsured'), (N'doaEff', N'DOAEFF'), (N'dorDoa', N'DORDOA'), (N'expDoa', N'EXPDOA'), (N'dpoDod', N'DPODOD'), (N'bordxDod', N'BORDOD'),
                 (N'invDor', N'INVDORINV'), (N'invDod', N'INVDOD'), (N'preDoa', N'PREDOA'), (N'folDod', N'FOLDOD'), (N'noOfDay', N'NoofDay')) m (k, col)
    CROSS APPLY (SELECT @c.value('(/c/*[local-name() = concat(sql:column("m.k"), "From")])[1]', 'int') AS val) f
    CROSS APPLY (SELECT @c.value('(/c/*[local-name() = concat(sql:column("m.k"), "To")])[1]', 'int') AS val) t
    WHERE f.val IS NOT NULL OR t.val IS NOT NULL;

    -- amount ranges (Claim Report 1: Actual Amt, App Amt)
    SELECT @w += CASE WHEN f.val IS NULL THEN N'' ELSE N' AND ' + m.col + N' >= ' + CONVERT(nvarchar(40), f.val) END + CASE WHEN t.val IS NULL THEN N'' ELSE N' AND ' + m.col + N' <= ' + CONVERT(nvarchar(40), t.val) END
    FROM (VALUES (N'actual', N'CLMTotalActual'), (N'approved', N'CLMTotalApproved')) m (k, col)
    CROSS APPLY (SELECT @c.value('(/c/*[local-name() = concat(sql:column("m.k"), "From")])[1]', 'decimal(19,2)') AS val) f
    CROSS APPLY (SELECT @c.value('(/c/*[local-name() = concat(sql:column("m.k"), "To")])[1]', 'decimal(19,2)') AS val) t
    WHERE f.val IS NOT NULL OR t.val IS NOT NULL;

    -- the "empty" ticks: rows where the field has no value
    SELECT @w += N' AND (' + m.col + N' Is null OR ' + m.col + N' = '''')'
    FROM (VALUES (N'blankHealthType', N'HLTCode'), (N'blankInsType', N'INSCode'), (N'blankMemberType', N'MBMMemberType'), (N'blankDataStatus', N'MBMDataStatus'),
                 (N'blankClaimability', N'CASClaimability'), (N'blankPolicyStatus', N'MBMStatus'), (N'blankCaseStatus', N'CASStatus'), (N'blankPending', N'CASPending'),
                 (N'blankExpired', N'MBMExpiredStatus'), (N'blankAgentCode', N'MBMAgentCode'), (N'blankPolicyNo', N'MBMPolicyNo'), (N'blankPayor', N'PAYCode'),
                 (N'blankGroupCompany', N'MBMGroupCompany'), (N'blankHospital', N'HOSName'), (N'blankHospitalGroup', N'HOSGRPName'), (N'blankDoctor', N'AttendDoctor'),
                 (N'blankDoa', N'CASDateAdmitted'), (N'blankDod', N'CASDischargeDate'), (N'blankDor', N'CaseRegDate'), (N'blankFirstDiag', N'FirstDiag'), (N'blankFinalDiag', N'FinalDiag'),
                 (N'blankRepCode', N'RepCode'), (N'blankRepCat', N'RepCatCode'), (N'blankPlan', N'PLNCode'), (N'blankPayorEff', N'MBMPayorEffDate'), (N'blankPayorExp', N'MBMPayorExpDate'),
                 (N'blankJoin', N'MBMFirstJoinedDate'), (N'blankDob', N'DOB'), (N'blankClaimNature', N'ClaimNatureCode'), (N'blankBordxNo', N'BordxRefNo'), (N'blankBordxDate', N'BordxDate'),
                 (N'blankPayTo', N'INVPayTo'), (N'blankDayInsured', N'DayInsured'), (N'blankDoaEff', N'DOAEFF'), (N'blankDorDoa', N'DORDOA'), (N'blankExpDoa', N'EXPDOA'),
                 (N'blankDpoDod', N'DPODOD'), (N'blankBordxDod', N'BORDOD'), (N'blankInvDor', N'INVDORINV'), (N'blankInvDod', N'INVDOD'), (N'blankPreDoa', N'PREDOA'),
                 (N'blankFolDod', N'FOLDOD'),
                 (N'blankRace', N'RACCode'), (N'blankSex', N'Sex'), (N'blankRelation', N'Relation'), (N'blankState', N'STACode'), (N'blankRenewal', N'MBMRenewFlag'), (N'blankTakeOver', N'MBMTakeOver'),
                 (N'blankPolYear', N'MBMPolicyYear'), (N'blankIcNo', N'ICNo'), (N'blankDow', N'ClaimOpenDate'), (N'blankPolicyStatusGroup', N'MBMStatus')) m (k, col)
    WHERE @c.value('(/c/*[local-name() = sql:column("m.k")])[1]', 'nvarchar(10)') = N'true';

    -- member type (P principal, S supplementary; none = both) and supplementary type (C combined limit, S separated limit; none = both)
    SET @v = NULLIF(LTRIM(RTRIM(@c.value('(/c/memberType)[1]', 'nvarchar(4000)'))), N''); SET @v2 = NULLIF(LTRIM(RTRIM(@c.value('(/c/supplementaryType)[1]', 'nvarchar(4000)'))), N'');
    IF @v = N'P' AND @v2 IS NULL SET @w += N' AND (MBMMemberType = ''P'' Or MBMMemberType = ''Q'') And MBMPatientCovID = ''00'' ';
    ELSE IF @v = N'P' AND @v2 = N'C' SET @w += N' AND MBMMemberType = ''P''  And MBMPatientCovID = ''00''';
    ELSE IF @v = N'P' AND @v2 = N'S' SET @w += N' AND MBMMemberType = ''Q'' And MBMPatientCovID = ''00''';
    ELSE IF @v = N'S' AND @v2 IS NULL SET @w += N' AND (MBMCMemberType = ''S'' OR MBMCMemberType = ''C'')';
    ELSE IF @v = N'S' AND @v2 = N'C' SET @w += N' AND MBMCMemberType = ''C''';
    ELSE IF @v = N'S' AND @v2 = N'S' SET @w += N' AND MBMCMemberType = ''S''';
    ELSE IF @v IS NULL AND @v2 = N'C' SET @w += N' AND (MBMMemberType = ''P'' OR MBMCMemberType = ''C'')';
    ELSE IF @v IS NULL AND @v2 = N'S' SET @w += N' AND (MBMMemberType = ''Q'' OR MBMCMemberType = ''S'')';

    -- claimability: a code, or one of the "All ..." groups of Claim Report 4
    SET @v = NULLIF(LTRIM(RTRIM(@c.value('(/c/claimability)[1]', 'nvarchar(4000)'))), N'');
    IF @v = N'1A' SET @w += N' AND (CASClaimability = ''AA'' OR CASClaimability = ''SA'' OR CASClaimability = ''NA'' OR CASClaimability = ''PA'' OR CASClaimability = ''RA'')';
    ELSE IF @v = N'1R' SET @w += N' AND (CASClaimability = ''RR'' OR CASClaimability = ''NR'' OR CASClaimability = ''PR'' OR CASClaimability = ''AR'' OR CASClaimability = ''BR'')';
    ELSE IF @v = N'1N' SET @w += N' AND (CASClaimability = ''NN'' OR CASClaimability = ''NA'' OR CASClaimability = ''NR'')';
    ELSE IF @v = N'1P' SET @w += N' AND (CASClaimability = ''PP'' OR CASClaimability = ''PA'' OR CASClaimability = ''PR'')';
    ELSE IF @v IS NOT NULL SET @w += N' AND CASClaimability = ' + genisis.DcuQuote(@v);

    -- Claim Report 1's policy status: 0 active, 1 cancel, 2 delete, 3 active and cancel, 4 active and suspended, 5 active, suspended and cancel, 6 suspended
    SET @i = @c.value('(/c/policyStatusGroup)[1]', 'int');
    IF @i = 0 SET @w += N' And MBMStatus = ''A''';
    ELSE IF @i = 1 SET @w += N' And MBMStatus = ''C''';
    ELSE IF @i = 2 SET @w += N' And MBMStatus = ''D''';
    ELSE IF @i = 3 SET @w += N' And (MBMStatus = ''A'' OR MBMStatus = ''C'')';
    ELSE IF @i = 4 SET @w += N' And (MBMStatus = ''A'' OR MBMStatus = ''S'')';
    ELSE IF @i = 5 SET @w += N' And (MBMStatus = ''A'' OR MBMStatus = ''C'' OR MBMStatus = ''S'')';
    ELSE IF @i = 6 SET @w += N' And MBMStatus = ''S''';

    -- Claim Report 1's stay types of the case and of the claim: 0 in-patient, 1 out-patient, 2 follow-up, 3 pre-hosp, 4 IP + OP, 5 follow-up + pre-hosp
    SELECT @w += N' AND ' + CASE x.i WHEN 0 THEN m.col + N' = ''I''' WHEN 1 THEN m.col + N' = ''O''' WHEN 2 THEN m.col + N' = ''F''' WHEN 3 THEN m.col + N' = ''P'''
                                      WHEN 4 THEN N'(' + m.col + N' = ''I'' OR ' + m.col + N' = ''O'')' ELSE N'(' + m.col + N' = ''F'' OR ' + m.col + N' = ''P'')' END
    FROM (VALUES (N'stayGroup', N'CASStayType'), (N'clmStayGroup', N'CLMStayType')) m (k, col)
    CROSS APPLY (SELECT @c.value('(/c/*[local-name() = sql:column("m.k")])[1]', 'int') AS i) x
    WHERE x.i BETWEEN 0 AND 5;

    -- Claim Report 1's renewal indicator: N new (or not set), P partial, R renew, T timely
    SET @v = NULLIF(LTRIM(RTRIM(@c.value('(/c/renewal)[1]', 'nvarchar(4000)'))), N'');
    IF @v = N'P' SET @w += N' AND (MBMRenewFlag = ''P'')';
    ELSE IF @v = N'N' SET @w += N' AND (MBMRenewFlag Is null OR MBMRenewFlag = '''' OR MBMRenewFlag = ''N'') ';
    ELSE IF @v = N'R' SET @w += N' AND (MBMRenewFlag = ''R'')';
    ELSE IF @v = N'T' SET @w += N' AND (MBMRenewFlag = ''T'')';

    -- Claim Report 1's claimability of the claim (worksheet status): a code, or one of the "All ..." groups
    SET @v = NULLIF(LTRIM(RTRIM(@c.value('(/c/clmClaimability)[1]', 'nvarchar(4000)'))), N'');
    IF @v = N'1A' SET @w += N' AND (CLMWSStatus = ''AA'' OR CLMWSStatus = ''SA'' OR CLMWSStatus = ''NA'' OR CLMWSStatus = ''PA'' OR CLMWSStatus = ''RA'')';
    ELSE IF @v = N'1R' SET @w += N' AND (CLMWSStatus = ''RR'' OR CLMWSStatus = ''NR'' OR CLMWSStatus = ''PR'' OR CLMWSStatus = ''AR'' OR CLMWSStatus = ''BR'' OR CLMWSStatus = ''XR'')';
    ELSE IF @v = N'1N' SET @w += N' AND (CLMWSStatus = ''NN'' OR CLMWSStatus = ''NA'' OR CLMWSStatus = ''NR'')';
    ELSE IF @v = N'1P' SET @w += N' AND (CLMWSStatus = ''PP'' OR CLMWSStatus = ''PA'' OR CLMWSStatus = ''PR'')';
    ELSE IF @v IS NOT NULL SET @w += N' AND CLMWSStatus = ' + genisis.DcuQuote(@v);

    -- case status: 0 open, 1 open and closed, 2 deleted, 3 all
    SET @i = @c.value('(/c/caseStatus)[1]', 'int');
    IF @i = 0 SET @w += N' AND CASStatus = ''O''';
    ELSE IF @i = 1 SET @w += N' AND (CASStatus = ''O'' OR CASStatus = ''C'')';
    ELSE IF @i = 2 SET @w += N' AND CASStatus = ''D''';

    -- case pending and claim pending: N no (or not set), Y yes
    SET @v = NULLIF(LTRIM(RTRIM(@c.value('(/c/casePending)[1]', 'nvarchar(4000)'))), N'');
    IF @v = N'N' SET @w += N' AND (CASPending = ''N'' OR CASPending = '''' OR CASPending IS NULL)';
    ELSE IF @v = N'Y' SET @w += N' AND CASPending = ''Y''';
    SET @v = NULLIF(LTRIM(RTRIM(@c.value('(/c/claimPending)[1]', 'nvarchar(4000)'))), N'');
    IF @v = N'N' SET @w += N' AND (CLMPending = ''N'' OR CLMPending = '''' OR CLMPending IS NULL)';
    ELSE IF @v = N'Y' SET @w += N' AND CLMPending = ''Y''';

    RETURN @w;
END
GO

-- ClaimReport1 .. ClaimReport4: the select of a form's case with the criteria, ordered and cut at @max rows.
CREATE OR ALTER PROCEDURE genisis.ClaimTrack_Run
    @form int, @case int, @criteria xml, @max int = 5001
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @select nvarchar(max), @group nvarchar(max), @order nvarchar(max);
    SELECT @select = d.sel, @group = d.grp, @order = d.ord
    FROM (VALUES
        -- Claim Report 3 (ClaimReport3): Date by Invoice No, by Case No, by Claim No; CLM Value Control; Bordx
        (3, 1, N'INVNo, CASNumber, ClaimVersion, INVDORINV, INVDOD, PREDOA, FOLDOD, CASDateAdmitted, CASDischargeDate, INVDate, INVEnteredDate, INVFolUpDate From genisis.WS_ClmRpt3Inv Where 0 = 0', N'', N'ORDER BY INVNo, CASNumber, ClaimVersion'),
        (3, 2, N'CASNumber, DayInsured, DOAEFF, DORDOA, DPODOD, EXPDOA, CASDateAdmitted, CASDischargeDate, CASTokenDate, MBMPayorEffDate, MBMPayorExpDate From genisis.WS_ClmRpt3Cas Where 0 = 0', N'', N'ORDER BY CASNumber'),
        (3, 3, N'CASNumber, ClaimVersion, DayInsured, DOAEFF, DORDOA, DPODOD, BORDOD, EXPDOA, CASDateAdmitted, CASDischargeDate, CaseRegDate, CASTokenDate, BordxDate, MBMPayorEffDate, MBMPayorExpDate From genisis.WS_ClmRpt3 Where 0 = 0', N'', N'ORDER BY CASNumber, ClaimVersion'),
        (3, 4, N'CASNumber, ClaimVersion, ClaimCloseDate, INVAmount, CLMExcess, INVPaidByMem, CLMPayableByMedix2H, CLMReimburse, CLMTotalActual, INVPayTo From genisis.WS_ClmRpt3Val Where 0 = 0', N'', N'ORDER BY CASNumber, ClaimVersion'),
        (3, 5, N'BordxRefNo, BordxDate, BordxNoClaims, SUM(CLMTotalActual) AS TotalActual, SUM(CLMTotalApproved) AS TotalApproved, BordxClaimAmt From genisis.WS_ClmRpt3 Where BordxRefNo IS NOT NULL', N'GROUP BY BordxRefNo, BordxDate, BordxNoClaims, BordxClaimAmt', N'ORDER BY BordxRefNo'),
        -- Claim Report 4 (ClaimReport4): General Listing, Cases & Worksheets (1), Cases without Worksheets (2) and its shorter version (4)
        (4, 1, N'CASNumber, ClaimVersion, MBMNumber, MBMPolicyNo, Relation, MBMName, PatientName, Sex, Ageband, ICNo, RACCode, HOSName, FirstDiag, FinalDiag, CASClaimability, CASStatus, CASDateAdmitted, CASDischargeDate, MBMPayorEffDate, MBMPayorExpDate, CLMTotalActual, CLMRecoveryPaidByM, CLMPayableByMedix2H, CASReserveAmount, CASAdmissionReason, AnnLimit, CASUDCode1, DOB, CaseRegDate From genisis.WS_ClmRpt4 Where 0 = 0', N'', N'ORDER BY CASNumber, ClaimVersion'),
        (4, 2, N'CASNumber, MBMNumber, MBMPolicyNo, MBMPatientCovID, MBMName, PatientName, MBMSex, AgeCode, Sex, Ageband, InsCode, PLNCode, HOSName, FirstDiag, FinalDiag, CASClaimability, CASStatus, MBMStatus, CASDateAdmitted, CASDischargeDate, MBMPayorEffDate, MBMPayorExpDate, CaseRegDate, NoofDay From genisis.WS_ClmRpt4 Where ClaimVersion is null', N'', N'ORDER BY CASNumber'),
        (4, 4, N'CASNumber, MBMNumber, MBMPolicyNo, CASClaimability, CASStatus, MBMStatus, CASDateAdmitted, CASDischargeDate, CaseRegDate, CASPAYType, CASPending, MBMDataStatus From genisis.WS_ClmRpt4 Where ClaimVersion is null', N'', N'ORDER BY CASNumber')
    ) d (form, cas, sel, grp, ord)
    WHERE d.form = @form AND d.cas = @case;

    IF @select IS NULL THROW 50000, N'Unknown claim report.', 1;
    DECLARE @sql nvarchar(max) = N'SELECT TOP (@max) ' + @select + genisis.ClaimTrack_Where(@criteria) + N' ' + @group + N' ' + @order;
    EXEC sp_executesql @sql, N'@max int', @max = @max;
END
GO

-- ComboListing: the hospitals and hospital groups (SearchHOS, SearchHospGrp); the insured types, payors, policy statuses and group companies are those of the DCU report (620_).
CREATE OR ALTER PROCEDURE genisis.ClaimTrack_Lookups
AS
BEGIN
    SET NOCOUNT ON;
    SELECT DISTINCT RTRIM(HOSName) AS Name FROM dbo.HOS WHERE NULLIF(RTRIM(HOSName), N'') IS NOT NULL ORDER BY Name;
    SELECT DISTINCT RTRIM(HOSGRPName) AS Name FROM dbo.HOSGRP WHERE NULLIF(RTRIM(HOSGRPName), N'') IS NOT NULL ORDER BY Name;
    -- Claim Report 1: the states (SearchState: the view's STACode holds the description) and the product categories (SearchProductCategory)
    SELECT DISTINCT RTRIM(STADescription) AS Name FROM dbo.STA WHERE NULLIF(RTRIM(STADescription), N'') IS NOT NULL ORDER BY Name;
    SELECT RTRIM(ProductCode) AS Code, RTRIM(ProductName) AS Name FROM genisis.Maint_ProductCategory WHERE NULLIF(RTRIM(ProductCode), N'') IS NOT NULL ORDER BY Code;
END
GO
