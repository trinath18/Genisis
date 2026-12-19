-- Hospital bill capture: Maintenance > Bill Templates (how each hospital's bill is read) and Invoice > Invoice Processing > Upload Bill (a hospital bill read by OCR, checked against the case and
-- turned into an invoice the user confirms). New tables in the genisis schema; nothing of the desktop's is changed.

-- One way of reading a hospital's bill: which pages are the bill (PageMarker), and in Rules (JSON the API reads and writes) the amount columns, the header labels and which bill line
-- or section goes to which invoice field. SampleCaptureId is the sample bill read by OCR, kept so the rules can be tried again without reading it again.
IF OBJECT_ID(N'genisis.BillTemplate', N'U') IS NULL
    CREATE TABLE genisis.BillTemplate (
        TemplateId int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_BillTemplate PRIMARY KEY,
        HOSCode nvarchar(10) NOT NULL, Name nvarchar(100) NOT NULL, Active bit NOT NULL CONSTRAINT DF_BillTemplate_Active DEFAULT (1),
        Rules nvarchar(max) NOT NULL, SampleCaptureId int NULL,
        LastUpdateUser nvarchar(20) NULL, LastUpdateDate datetime NULL);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_BillTemplate_HOSCode' AND object_id = OBJECT_ID(N'genisis.BillTemplate'))
    CREATE INDEX IX_BillTemplate_HOSCode ON genisis.BillTemplate (HOSCode);
GO

-- A bill (Kind B, for a case) or a template's sample (Kind S) and what OCR read from it. Status: Q waiting, R being read, D read, F failed. Ocr is the text read, by page, with positions (JSON).
-- InvoiceIndex is the invoice saved from the bill.
IF OBJECT_ID(N'genisis.BillCapture', N'U') IS NULL
    CREATE TABLE genisis.BillCapture (
        CaptureId int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_BillCapture PRIMARY KEY,
        Kind char(1) NOT NULL, CASNumber nvarchar(15) NULL, TemplateId int NULL,
        FileName nvarchar(200) NOT NULL, FileData varbinary(max) NOT NULL,
        Status char(1) NOT NULL CONSTRAINT DF_BillCapture_Status DEFAULT ('Q'), PageCount int NULL, PagesRead int NOT NULL CONSTRAINT DF_BillCapture_PagesRead DEFAULT (0),
        Error nvarchar(1000) NULL, Ocr nvarchar(max) NULL, InvoiceIndex int NULL,
        CreatedBy nvarchar(20) NULL, CreatedDate datetime NOT NULL, ReadDate datetime NULL);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_BillCapture_CASNumber' AND object_id = OBJECT_ID(N'genisis.BillCapture'))
    CREATE INDEX IX_BillCapture_CASNumber ON genisis.BillCapture (CASNumber);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_BillCapture_Status' AND object_id = OBJECT_ID(N'genisis.BillCapture'))
    CREATE INDEX IX_BillCapture_Status ON genisis.BillCapture (Status, CaptureId);
GO

-- The hospitals a template can be for.
CREATE OR ALTER PROCEDURE genisis.BillTemplate_Hospitals
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RTRIM(h.HOSCode) AS Code, RTRIM(h.HOSName) AS Name FROM dbo.HOS h ORDER BY h.HOSName, h.HOSCode;
END
GO

-- The templates, of one hospital or of all, with the state of their sample.
CREATE OR ALTER PROCEDURE genisis.BillTemplate_List
    @hos nvarchar(4000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT t.TemplateId, RTRIM(t.HOSCode) AS HospitalCode, RTRIM(h.HOSName) AS HospitalName, t.Name, t.Active, t.SampleCaptureId, c.FileName AS SampleName, c.Status AS SampleStatus,
        RTRIM(t.LastUpdateUser) AS LastUpdateUser, t.LastUpdateDate
    FROM genisis.BillTemplate t
    LEFT JOIN dbo.HOS h ON h.HOSCode = t.HOSCode
    LEFT JOIN genisis.BillCapture c ON c.CaptureId = t.SampleCaptureId
    WHERE @hos IS NULL OR t.HOSCode = @hos
    ORDER BY h.HOSName, t.HOSCode, t.Name, t.TemplateId;
END
GO

-- One template with its rules.
CREATE OR ALTER PROCEDURE genisis.BillTemplate_Get
    @id int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT t.TemplateId, RTRIM(t.HOSCode) AS HospitalCode, RTRIM(h.HOSName) AS HospitalName, t.Name, t.Active, t.Rules, t.SampleCaptureId, c.FileName AS SampleName, c.Status AS SampleStatus,
        RTRIM(t.LastUpdateUser) AS LastUpdateUser, t.LastUpdateDate
    FROM genisis.BillTemplate t
    LEFT JOIN dbo.HOS h ON h.HOSCode = t.HOSCode
    LEFT JOIN genisis.BillCapture c ON c.CaptureId = t.SampleCaptureId
    WHERE t.TemplateId = @id;
END
GO

-- The template a hospital's bills are read with: its active one changed last.
CREATE OR ALTER PROCEDURE genisis.BillTemplate_ForHospital
    @hos nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (1) t.TemplateId, RTRIM(t.HOSCode) AS HospitalCode, RTRIM(h.HOSName) AS HospitalName, t.Name, t.Active, t.Rules, t.SampleCaptureId,
        RTRIM(t.LastUpdateUser) AS LastUpdateUser, t.LastUpdateDate
    FROM genisis.BillTemplate t
    LEFT JOIN dbo.HOS h ON h.HOSCode = t.HOSCode
    WHERE t.HOSCode = @hos AND t.Active = 1
    ORDER BY t.LastUpdateDate DESC, t.TemplateId DESC;
END
GO

-- Adds a template (@id NULL) or changes one. Result: the template's id; -1 the hospital is not in HOS; -2 no such template.
CREATE OR ALTER PROCEDURE genisis.BillTemplate_Save
    @id int = NULL, @hos nvarchar(4000), @name nvarchar(4000), @active bit, @rules nvarchar(max), @userCode nvarchar(4000), @now datetime
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.HOS WHERE HOSCode = @hos)
    BEGIN
        SELECT -1 AS Result;
        RETURN;
    END
    IF @id IS NULL
    BEGIN
        INSERT genisis.BillTemplate (HOSCode, Name, Active, Rules, LastUpdateUser, LastUpdateDate) VALUES (@hos, @name, @active, @rules, @userCode, @now);
        SELECT CAST(SCOPE_IDENTITY() AS int) AS Result;
        RETURN;
    END
    UPDATE genisis.BillTemplate SET HOSCode = @hos, Name = @name, Active = @active, Rules = @rules, LastUpdateUser = @userCode, LastUpdateDate = @now WHERE TemplateId = @id;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN -2 ELSE @id END AS Result;
END
GO

-- Removes a template and its sample; bills read with it keep their reading. Result: 0 removed, 1 not found.
CREATE OR ALTER PROCEDURE genisis.BillTemplate_Delete
    @id int
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM genisis.BillTemplate WHERE TemplateId = @id)
    BEGIN
        SELECT 1 AS Result;
        RETURN;
    END
    DELETE genisis.BillCapture WHERE Kind = 'S' AND TemplateId = @id;
    DELETE genisis.BillTemplate WHERE TemplateId = @id;
    SELECT 0 AS Result;
END
GO

-- Stores a bill or a sample to be read. A sample becomes its template's sample (the one it replaces is removed). Result: the capture's id; -2 no such template.
CREATE OR ALTER PROCEDURE genisis.BillCapture_Add
    @kind char(1), @cas nvarchar(4000) = NULL, @templateId int = NULL, @fileName nvarchar(4000), @data varbinary(max), @userCode nvarchar(4000), @now datetime
AS
BEGIN
    SET NOCOUNT ON;
    IF @templateId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM genisis.BillTemplate WHERE TemplateId = @templateId)
    BEGIN
        SELECT -2 AS Result;
        RETURN;
    END
    DECLARE @id int;
    INSERT genisis.BillCapture (Kind, CASNumber, TemplateId, FileName, FileData, Status, CreatedBy, CreatedDate) VALUES (@kind, @cas, @templateId, @fileName, @data, 'Q', @userCode, @now);
    SET @id = CAST(SCOPE_IDENTITY() AS int);
    IF @kind = 'S'
    BEGIN
        DELETE genisis.BillCapture WHERE Kind = 'S' AND TemplateId = @templateId AND CaptureId <> @id;
        UPDATE genisis.BillTemplate SET SampleCaptureId = @id WHERE TemplateId = @templateId;
    END
    SELECT @id AS Result;
END
GO

-- A capture without its file: its state and, once read, the OCR text.
CREATE OR ALTER PROCEDURE genisis.BillCapture_Get
    @id int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT c.CaptureId, c.Kind, RTRIM(c.CASNumber) AS CaseNo, c.TemplateId, c.FileName, c.Status, c.PageCount, c.PagesRead, c.Error, c.Ocr, c.InvoiceIndex, RTRIM(c.CreatedBy) AS CreatedBy,
        c.CreatedDate, c.ReadDate
    FROM genisis.BillCapture c
    WHERE c.CaptureId = @id;
END
GO

-- The file of a capture.
CREATE OR ALTER PROCEDURE genisis.BillCapture_File
    @id int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT c.FileName, c.FileData FROM genisis.BillCapture c WHERE c.CaptureId = @id;
END
GO

-- The bills uploaded for a case, the latest first.
CREATE OR ALTER PROCEDURE genisis.BillCapture_ListForCase
    @cas nvarchar(4000)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT c.CaptureId, c.Kind, RTRIM(c.CASNumber) AS CaseNo, c.TemplateId, c.FileName, c.Status, c.PageCount, c.PagesRead, c.Error, c.InvoiceIndex, RTRIM(c.CreatedBy) AS CreatedBy,
        c.CreatedDate, c.ReadDate
    FROM genisis.BillCapture c
    WHERE c.Kind = 'B' AND c.CASNumber = @cas
    ORDER BY c.CaptureId DESC;
END
GO

-- Takes the oldest waiting capture to be read (one reader at a time per capture: READPAST skips one another reader holds) and marks it R. Returns it with its file and, through its
-- template, the page marker and grand-total label the reader stops on; nothing when none is waiting.
CREATE OR ALTER PROCEDURE genisis.BillCapture_Claim
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @id int;
    BEGIN TRANSACTION;
    SELECT TOP (1) @id = CaptureId FROM genisis.BillCapture WITH (UPDLOCK, READPAST, ROWLOCK) WHERE Status = 'Q' ORDER BY CaptureId;
    IF @id IS NOT NULL
        UPDATE genisis.BillCapture SET Status = 'R', PagesRead = 0, Error = NULL WHERE CaptureId = @id;
    COMMIT TRANSACTION;
    SELECT c.CaptureId, c.Kind, c.FileName, c.FileData, t.Rules
    FROM genisis.BillCapture c
    LEFT JOIN genisis.BillTemplate t ON t.TemplateId = c.TemplateId
    WHERE c.CaptureId = @id;
END
GO

-- Pages found and pages read so far.
CREATE OR ALTER PROCEDURE genisis.BillCapture_Progress
    @id int, @pageCount int, @pagesRead int
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE genisis.BillCapture SET PageCount = @pageCount, PagesRead = @pagesRead WHERE CaptureId = @id;
END
GO

-- The end of a reading: D with the OCR text, or F with the reason.
CREATE OR ALTER PROCEDURE genisis.BillCapture_Finish
    @id int, @status char(1), @error nvarchar(4000) = NULL, @ocr nvarchar(max) = NULL, @now datetime
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE genisis.BillCapture SET Status = @status, Error = LEFT(@error, 1000), Ocr = @ocr, ReadDate = @now WHERE CaptureId = @id;
END
GO

-- Captures left being read when the API stopped are read again.
CREATE OR ALTER PROCEDURE genisis.BillCapture_ResetRunning
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE genisis.BillCapture SET Status = 'Q', PagesRead = 0 WHERE Status = 'R';
END
GO

-- Marks the invoice saved from a bill. Result: 0 done, 1 not found.
CREATE OR ALTER PROCEDURE genisis.BillCapture_SetInvoice
    @id int, @cas nvarchar(4000), @invoiceIndex int
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE genisis.BillCapture SET InvoiceIndex = @invoiceIndex WHERE CaptureId = @id AND Kind = 'B' AND CASNumber = @cas;
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result;
END
GO

-- Removes a bill uploaded by mistake, with its file and what was read (never a template's sample). A bill an invoice was saved from is kept while that invoice is there.
-- Result: 0 removed, 1 not found, 2 an invoice was saved from it.
CREATE OR ALTER PROCEDURE genisis.BillCapture_Delete
    @id int
AS
BEGIN
    SET NOCOUNT ON;
    DELETE c FROM genisis.BillCapture c
    WHERE c.CaptureId = @id AND c.Kind = 'B' AND NOT EXISTS (SELECT 1 FROM genisis.WS_ClaimInvoice i WHERE i.INVIndex = c.InvoiceIndex);
    IF @@ROWCOUNT > 0
    BEGIN
        SELECT 0 AS Result;
        RETURN;
    END
    SELECT CASE WHEN EXISTS (SELECT 1 FROM genisis.BillCapture WHERE CaptureId = @id AND Kind = 'B') THEN 2 ELSE 1 END AS Result;
END
GO

-- Reads a template's sample again (after its page marker changed). Result: 0 queued, 1 not found or being read.
CREATE OR ALTER PROCEDURE genisis.BillCapture_Requeue
    @id int
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE genisis.BillCapture SET Status = 'Q', PagesRead = 0, Error = NULL, Ocr = NULL, ReadDate = NULL WHERE CaptureId = @id AND Status <> 'R';
    SELECT CASE WHEN @@ROWCOUNT = 0 THEN 1 ELSE 0 END AS Result;
END
GO
