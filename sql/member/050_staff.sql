SET QUOTED_IDENTIFIER, ANSI_NULLS ON;
GO
-- Member portal requests, staff side: called by the staff API (Genisis.Api), so these are in the genisis schema and the member portal's login cannot run them.

-- @open: 1 = only those still to be decided (submitted, under review or waiting for the member, with no letter issued yet); 0 = all.
CREATE OR ALTER PROCEDURE genisis.MemberLetter_List
    @open bit = 1, @search nvarchar(60) = NULL, @max int = 200
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (@max) r.RequestNo, r.Status, RTRIM(r.MemberNo) AS MemberNo, r.CoverId, CASE WHEN r.CoverId = N'00' THEN RTRIM(m.MBMName) ELSE RTRIM(p.MBMCName) END AS Patient,
        r.HospitalCode, RTRIM(h.HOSName) AS Hospital, r.AdmissionType, r.AdmissionDate, r.Nights, r.Estimate, RTRIM(r.CaseNo) AS CaseNo, l.LetterNo, r.CreatedAt, r.UpdatedAt,
        (SELECT COUNT(*) FROM memberportal.LetterRequestDocument d WHERE d.RequestId = r.RequestId) AS Documents
    FROM memberportal.LetterRequest r
    LEFT JOIN dbo.MBM m ON m.MBMNumber = r.MemberNo
    LEFT JOIN dbo.MBMCoveredPersons p ON p.MBMCNumber = r.MemberNo AND p.MBMCCoverID = r.CoverId
    LEFT JOIN dbo.HOS h ON h.HOSCode = r.HospitalCode
    OUTER APPLY memberportal.IssuedLetter(r.CaseNo) l
    WHERE (@open = 0 OR (r.Status <> 'D' AND l.LetterNo IS NULL))
      AND (@search IS NULL OR r.RequestNo = @search OR r.MemberNo = @search OR r.CaseNo = @search)
    ORDER BY r.AdmissionDate, r.RequestId;
END
GO

CREATE OR ALTER PROCEDURE genisis.MemberLetter_Get
    @requestNo nvarchar(40)
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @id int = (SELECT RequestId FROM memberportal.LetterRequest WHERE RequestNo = @requestNo);
    SELECT r.RequestNo, r.Status, RTRIM(r.MemberNo) AS MemberNo, r.CoverId, CASE WHEN r.CoverId = N'00' THEN RTRIM(m.MBMName) ELSE RTRIM(p.MBMCName) END AS Patient,
        r.HospitalCode, RTRIM(h.HOSName) AS Hospital, r.AdmissionType, r.AdmissionDate, r.Nights, r.Estimate, RTRIM(r.CaseNo) AS CaseNo, l.LetterNo, r.CreatedAt, r.UpdatedAt,
        (SELECT COUNT(*) FROM memberportal.LetterRequestDocument d WHERE d.RequestId = r.RequestId) AS Documents,
        r.Reason, r.Doctor, r.Phone, r.LimitLeft
    FROM memberportal.LetterRequest r
    LEFT JOIN dbo.MBM m ON m.MBMNumber = r.MemberNo
    LEFT JOIN dbo.MBMCoveredPersons p ON p.MBMCNumber = r.MemberNo AND p.MBMCCoverID = r.CoverId
    LEFT JOIN dbo.HOS h ON h.HOSCode = r.HospitalCode
    OUTER APPLY memberportal.IssuedLetter(r.CaseNo) l
    WHERE r.RequestId = @id;
    SELECT Status, Note, ByUser, At FROM memberportal.LetterRequestEvent WHERE RequestId = @id ORDER BY EventId;
    SELECT DocumentId, FileName, ContentType, Bytes, UploadedAt FROM memberportal.LetterRequestDocument WHERE RequestId = @id ORDER BY DocumentId;
END
GO

CREATE OR ALTER PROCEDURE genisis.MemberLetter_Document
    @requestNo nvarchar(40), @documentId int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT d.FileName, d.ContentType, d.Content FROM memberportal.LetterRequestDocument d
    JOIN memberportal.LetterRequest r ON r.RequestId = d.RequestId WHERE r.RequestNo = @requestNo AND d.DocumentId = @documentId;
END
GO

-- Asks the member for information (I) or declines (D), with the note the member reads. Result: 0 done, 1 no such request, 2 declined already or its letter is issued.
CREATE OR ALTER PROCEDURE genisis.MemberLetter_SetStatus
    @requestNo nvarchar(40), @status char(1), @note nvarchar(1000), @user nvarchar(50)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @id int = (SELECT RequestId FROM memberportal.LetterRequest WHERE RequestNo = @requestNo);
    IF @id IS NULL BEGIN SELECT 1; RETURN; END
    BEGIN TRANSACTION;
        UPDATE r SET Status = @status, UpdatedAt = GETDATE() FROM memberportal.LetterRequest r
        WHERE r.RequestId = @id AND r.Status <> 'D' AND NOT EXISTS (SELECT 1 FROM memberportal.IssuedLetter(r.CaseNo));
        IF @@ROWCOUNT = 0 BEGIN ROLLBACK; SELECT 2; RETURN; END
        INSERT memberportal.LetterRequestEvent (RequestId, Status, Note, ByUser) VALUES (@id, @status, @note, @user);
    COMMIT;
    SELECT 0;
END
GO

-- Links the request to the case registered for it (Under review). When a guarantee letter is issued on that case the member sees the request approved.
-- Result: 0 done, 1 no such request, 2 the request is declined or already has its letter, 3 no such case, 4 the case is another member's or patient's, 5 another request has the case.
CREATE OR ALTER PROCEDURE genisis.MemberLetter_LinkCase
    @requestNo nvarchar(40), @caseNo nvarchar(15), @user nvarchar(50)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @id int, @member nvarchar(15), @cover nvarchar(5), @caseMember nvarchar(15), @casePatient nvarchar(5);
    SELECT @id = RequestId, @member = MemberNo, @cover = CoverId FROM memberportal.LetterRequest WHERE RequestNo = @requestNo;
    IF @id IS NULL BEGIN SELECT 1; RETURN; END
    SELECT @caseMember = RTRIM(MBMNumber), @casePatient = RTRIM(MBMPatientCovID) FROM dbo.CAS WHERE CASNumber = @caseNo AND RTRIM(ISNULL(CASStatus, '')) <> 'D';
    IF @caseMember IS NULL BEGIN SELECT 3; RETURN; END
    IF @caseMember <> @member OR @casePatient <> @cover BEGIN SELECT 4; RETURN; END
    BEGIN TRANSACTION;
        IF EXISTS (SELECT 1 FROM memberportal.LetterRequest WITH (UPDLOCK, HOLDLOCK) WHERE CaseNo = @caseNo AND RequestId <> @id AND Status <> 'D') BEGIN ROLLBACK; SELECT 5; RETURN; END
        UPDATE r SET Status = 'V', CaseNo = @caseNo, UpdatedAt = GETDATE() FROM memberportal.LetterRequest r
        WHERE r.RequestId = @id AND r.Status <> 'D' AND NOT EXISTS (SELECT 1 FROM memberportal.IssuedLetter(r.CaseNo));
        IF @@ROWCOUNT = 0 BEGIN ROLLBACK; SELECT 2; RETURN; END
        INSERT memberportal.LetterRequestEvent (RequestId, Status, ByUser) VALUES (@id, 'V', @user);
    COMMIT;
    SELECT 0;
END
GO
SET NOEXEC OFF;
GO
