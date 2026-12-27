SET QUOTED_IDENTIFIER, ANSI_NULLS ON;
GO
-- Member portal: guarantee letter requests.

-- A member's letters: the requests sent from the portal, and the letters already issued on the membership's cases that no request is linked to. Status:
--   Submitted, UnderReview, InfoNeeded, Rejected   the request's own state (Rejected also when the linked case is)
--   Approved                                       an open letter has been issued on the case
--   Closed                                         the case's letters are all closed
CREATE OR ALTER FUNCTION memberportal.Letters (@memberNo nvarchar(15), @today date)
RETURNS TABLE
AS
RETURN
(
    SELECT CAST(r.RequestNo AS nvarchar(40)) AS Ref, r.RequestId, r.CoverId, r.HospitalCode, CAST(r.AdmissionDate AS datetime) AS AdmissionDate, r.CreatedAt AS SentOn, RTRIM(r.CaseNo) AS CaseNo,
        l.LetterNo, l.IssuedOn, l.Amount, l.Purpose,
        CASE WHEN r.Status = 'D' THEN 'Rejected' WHEN l.Closed = 0 THEN 'Approved' WHEN l.Closed = 1 THEN 'Closed'
             WHEN RTRIM(c.CASClaimability) IN ('RR', 'NR', 'PR', 'AR', 'BR', 'ER') THEN 'Rejected'
             WHEN r.Status = 'I' THEN 'InfoNeeded' WHEN r.Status = 'V' THEN 'UnderReview' ELSE 'Submitted' END AS Status
    FROM memberportal.LetterRequest r
    LEFT JOIN dbo.CAS c ON c.CASNumber = r.CaseNo AND c.MBMNumber = r.MemberNo
    OUTER APPLY memberportal.IssuedLetter(c.CASNumber) l
    WHERE r.MemberNo = @memberNo
    UNION ALL
    SELECT l.LetterNo, NULL, RTRIM(c.MBMPatientCovID), RTRIM(c.CASHOSCode), COALESCE(c.CASDateAdmitted, c.CaseRegDate), NULL, RTRIM(c.CASNumber),
        l.LetterNo, l.IssuedOn, l.Amount, l.Purpose, CASE WHEN l.Closed = 1 THEN 'Closed' ELSE 'Approved' END
    FROM dbo.CAS c
    CROSS APPLY memberportal.IssuedLetter(c.CASNumber) l
    WHERE c.MBMNumber = @memberNo AND RTRIM(ISNULL(c.CASStatus, '')) <> 'D'
      AND NOT EXISTS (SELECT 1 FROM memberportal.LetterRequest r WHERE r.CaseNo = c.CASNumber AND r.MemberNo = @memberNo AND r.Status <> 'D')
)
GO

CREATE OR ALTER PROCEDURE memberportal.Me_Letters
    @memberNo nvarchar(15), @today date
AS
BEGIN
    SET NOCOUNT ON;
    SELECT l.Ref, l.CoverId, p.Name AS Patient, RTRIM(h.HOSName) AS Hospital, l.AdmissionDate, l.SentOn, l.LetterNo, l.IssuedOn, l.Amount, l.Status,
        CASE WHEN l.Status = 'InfoNeeded' THEN (SELECT TOP (1) e.Note FROM memberportal.LetterRequestEvent e WHERE e.RequestId = l.RequestId AND e.Status = 'I' ORDER BY e.EventId DESC) END AS Note
    FROM memberportal.Letters(@memberNo, @today) l
    LEFT JOIN memberportal.People(@memberNo, @today) p ON p.CoverId = l.CoverId
    LEFT JOIN dbo.HOS h ON h.HOSCode = l.HospitalCode
    ORDER BY COALESCE(l.SentOn, l.IssuedOn) DESC, l.Ref DESC;
END
GO

-- One letter: the letter, its history (the member sees no staff names) and the documents sent with it.
CREATE OR ALTER PROCEDURE memberportal.Me_Letter
    @memberNo nvarchar(15), @today date, @ref nvarchar(40)
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @id int = (SELECT TOP (1) RequestId FROM memberportal.LetterRequest WHERE MemberNo = @memberNo AND RequestNo = @ref);
    SELECT l.Ref, l.CoverId, p.Name AS Patient, p.Relationship, p.DateOfBirth, RTRIM(h.HOSName) AS Hospital, l.AdmissionDate, l.SentOn, l.CaseNo, l.LetterNo, l.IssuedOn, l.Amount, l.Purpose, l.Status,
        r.AdmissionType, r.Nights, r.Reason, r.Doctor, r.Estimate, r.Phone
    FROM memberportal.Letters(@memberNo, @today) l
    LEFT JOIN memberportal.LetterRequest r ON r.RequestId = l.RequestId
    LEFT JOIN memberportal.People(@memberNo, @today) p ON p.CoverId = l.CoverId
    LEFT JOIN dbo.HOS h ON h.HOSCode = l.HospitalCode
    WHERE l.Ref = @ref;

    SELECT CASE e.Status WHEN 'S' THEN 'Submitted' WHEN 'V' THEN 'UnderReview' WHEN 'I' THEN 'InfoNeeded' ELSE 'Rejected' END AS Status, e.Note, e.At,
        CAST(CASE WHEN e.ByUser IS NULL THEN 1 ELSE 0 END AS bit) AS ByMember
    FROM memberportal.LetterRequestEvent e WHERE e.RequestId = @id ORDER BY e.EventId;

    SELECT FileName, Bytes, UploadedAt FROM memberportal.LetterRequestDocument WHERE RequestId = @id ORDER BY DocumentId;
END
GO

-- Sends a request. The rules are checked here again, under the member's own lock, whatever the app already checked. Result:
--   0 sent (Ref), 1 the person is not an active member, 2 the hospital is not one the member can use, 3 the same request is already open,
--   4 too many open requests, 5 the admission date is out of range.
CREATE OR ALTER PROCEDURE memberportal.Me_LetterCreate
    @memberNo nvarchar(15), @today date, @coverId nvarchar(5), @hospitalCode nvarchar(10), @admissionType varchar(20), @admissionDate date, @nights int,
    @reason nvarchar(500), @doctor nvarchar(120) = NULL, @estimate decimal(12, 2), @phone nvarchar(30) = NULL, @maxOpen int = 10
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @state varchar(20), @left decimal(14, 2), @end datetime, @id int, @open int, @same int, @lock nvarchar(100) = N'memberportal.letter.' + @memberNo;
    SELECT @state = State, @left = LimitLeft, @end = CoverEnds FROM memberportal.People(@memberNo, @today) WHERE CoverId = @coverId;
    IF @state IS NULL OR @state <> 'Active' OR @admissionDate > @end BEGIN SELECT 1 AS Result, CAST(NULL AS nvarchar(40)) AS Ref; RETURN; END
    IF @admissionDate < @today OR @admissionDate > DATEADD(day, 90, @today) BEGIN SELECT 5 AS Result, CAST(NULL AS nvarchar(40)) AS Ref; RETURN; END
    IF NOT EXISTS (SELECT 1 FROM memberportal.Hospitals(@memberNo, @today) WHERE Code = @hospitalCode) BEGIN SELECT 2 AS Result, CAST(NULL AS nvarchar(40)) AS Ref; RETURN; END

    BEGIN TRANSACTION;
        EXEC sp_getapplock @Resource = @lock, @LockMode = 'Exclusive', @LockTimeout = 10000;
        SELECT @open = COUNT(*), @same = SUM(CASE WHEN l.CoverId = @coverId AND l.HospitalCode = @hospitalCode AND l.AdmissionDate = @admissionDate THEN 1 ELSE 0 END)
        FROM memberportal.Letters(@memberNo, @today) l WHERE l.RequestId IS NOT NULL AND l.Status IN ('Submitted', 'UnderReview', 'InfoNeeded');
        IF ISNULL(@same, 0) > 0 BEGIN ROLLBACK; SELECT 3 AS Result, CAST(NULL AS nvarchar(40)) AS Ref; RETURN; END
        IF @open >= @maxOpen BEGIN ROLLBACK; SELECT 4 AS Result, CAST(NULL AS nvarchar(40)) AS Ref; RETURN; END
        INSERT memberportal.LetterRequest (MemberNo, CoverId, HospitalCode, AdmissionType, AdmissionDate, Nights, Reason, Doctor, Estimate, Phone, LimitLeft)
        VALUES (@memberNo, @coverId, @hospitalCode, @admissionType, @admissionDate, @nights, @reason, @doctor, @estimate, @phone, @left);
        SET @id = SCOPE_IDENTITY();
        INSERT memberportal.LetterRequestEvent (RequestId, Status) VALUES (@id, 'S');
    COMMIT;
    SELECT 0 AS Result, CAST(RequestNo AS nvarchar(40)) AS Ref FROM memberportal.LetterRequest WHERE RequestId = @id;
END
GO

-- Adds a document to a request that is still open. Result: 0 added, 1 no such request, 2 the request is closed, 3 too many documents.
CREATE OR ALTER PROCEDURE memberportal.Me_LetterDocumentAdd
    @memberNo nvarchar(15), @today date, @ref nvarchar(40), @fileName nvarchar(150), @contentType varchar(50), @content varbinary(max), @maxDocuments int = 10
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @id int, @status varchar(20);
    SELECT @id = RequestId, @status = Status FROM memberportal.Letters(@memberNo, @today) WHERE Ref = @ref AND RequestId IS NOT NULL;
    IF @id IS NULL BEGIN SELECT 1; RETURN; END
    IF @status NOT IN ('Submitted', 'UnderReview', 'InfoNeeded') BEGIN SELECT 2; RETURN; END
    INSERT memberportal.LetterRequestDocument (RequestId, FileName, ContentType, Bytes, Content)
    SELECT @id, @fileName, @contentType, DATALENGTH(@content), @content
    WHERE (SELECT COUNT(*) FROM memberportal.LetterRequestDocument WITH (UPDLOCK, HOLDLOCK) WHERE RequestId = @id) < @maxDocuments;
    IF @@ROWCOUNT = 0 SELECT 3 ELSE SELECT 0;
END
GO

-- The member's answer to "information needed": the request goes back to the staff. Result: 0 sent, 1 no such request, 2 nothing was asked.
CREATE OR ALTER PROCEDURE memberportal.Me_LetterReply
    @memberNo nvarchar(15), @ref nvarchar(40), @note nvarchar(1000)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @id int = (SELECT RequestId FROM memberportal.LetterRequest WHERE MemberNo = @memberNo AND RequestNo = @ref), @status char(1);
    IF @id IS NULL BEGIN SELECT 1; RETURN; END
    BEGIN TRANSACTION;
        UPDATE memberportal.LetterRequest SET @status = Status = CASE WHEN CaseNo IS NULL THEN 'S' ELSE 'V' END, UpdatedAt = GETDATE() WHERE RequestId = @id AND Status = 'I';
        IF @@ROWCOUNT = 0 BEGIN ROLLBACK; SELECT 2; RETURN; END
        INSERT memberportal.LetterRequestEvent (RequestId, Status, Note) VALUES (@id, @status, @note);
    COMMIT;
    SELECT 0;
END
GO
