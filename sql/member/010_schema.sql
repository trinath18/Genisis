SET QUOTED_IDENTIFIER, ANSI_NULLS ON;
GO
-- Member portal: schema and tables. Run on the main database (HISDB), after sql/genisis-main.sql.
-- These are new tables in a schema of their own. No existing table is changed. Safe to run again.
SET NOEXEC OFF;
SET NOCOUNT ON;
IF OBJECT_ID(N'dbo.MBM', N'U') IS NULL OR OBJECT_ID(N'genisis.Maint_CASLG', N'SN') IS NULL OR OBJECT_ID(N'genisis.WS_Claim', N'SN') IS NULL
BEGIN
    RAISERROR(N'STOPPED: run this on the main database, after sql/genisis-main.sql (dbo.MBM and the genisis synonyms must exist).', 16, 1);
    SET NOEXEC ON;
END
GO
IF SCHEMA_ID(N'memberportal') IS NULL EXEC (N'CREATE SCHEMA memberportal AUTHORIZATION dbo');
GO

-- One-time sign-in codes. Only a keyed hash of the code is stored.
IF OBJECT_ID(N'memberportal.LoginCode', N'U') IS NULL
CREATE TABLE memberportal.LoginCode
(
    ChallengeId uniqueidentifier NOT NULL CONSTRAINT PK_mp_LoginCode PRIMARY KEY NONCLUSTERED,
    MemberNo nvarchar(15) NOT NULL,
    CodeHash binary(32) NOT NULL,
    CreatedUtc datetime2(0) NOT NULL CONSTRAINT DF_mp_LoginCode_Created DEFAULT SYSUTCDATETIME(),
    ExpiresUtc datetime2(0) NOT NULL,
    Attempts int NOT NULL CONSTRAINT DF_mp_LoginCode_Attempts DEFAULT 0,
    UsedUtc datetime2(0) NULL,
    ClientIp varchar(45) NULL
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_mp_LoginCode_Member' AND object_id = OBJECT_ID(N'memberportal.LoginCode'))
    CREATE CLUSTERED INDEX IX_mp_LoginCode_Member ON memberportal.LoginCode (MemberNo, CreatedUtc);
GO

-- Refresh tokens: one row per token, hashed. A family is one sign-in on one device; its end date never moves.
IF OBJECT_ID(N'memberportal.RefreshToken', N'U') IS NULL
CREATE TABLE memberportal.RefreshToken
(
    TokenHash binary(32) NOT NULL CONSTRAINT PK_mp_RefreshToken PRIMARY KEY,
    FamilyId uniqueidentifier NOT NULL,
    MemberNo nvarchar(15) NOT NULL,
    Client varchar(20) NOT NULL,
    CreatedUtc datetime2(3) NOT NULL CONSTRAINT DF_mp_RefreshToken_Created DEFAULT SYSUTCDATETIME(),
    FamilyExpiresUtc datetime2(0) NOT NULL,
    ReplacedUtc datetime2(3) NULL,
    RevokedUtc datetime2(3) NULL
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_mp_RefreshToken_Family' AND object_id = OBJECT_ID(N'memberportal.RefreshToken'))
    CREATE INDEX IX_mp_RefreshToken_Family ON memberportal.RefreshToken (FamilyId);
GO

-- Guarantee letter requests. Status: S submitted, V under review (linked to a case), I information needed, D declined.
-- "Approved" is never stored: it is read from the letters issued on the linked case.
IF OBJECT_ID(N'memberportal.LetterRequest', N'U') IS NULL
CREATE TABLE memberportal.LetterRequest
(
    RequestId int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_mp_LetterRequest PRIMARY KEY,
    RequestNo AS (CAST('GLR-' + RIGHT('0000000' + CAST(RequestId AS varchar(10)), 7) AS varchar(12))) PERSISTED,
    MemberNo nvarchar(15) NOT NULL,
    CoverId nvarchar(5) NOT NULL,
    HospitalCode nvarchar(10) NOT NULL,
    AdmissionType varchar(20) NOT NULL CONSTRAINT CK_mp_LetterRequest_Type CHECK (AdmissionType IN ('Planned', 'DaySurgery', 'Maternity')),
    AdmissionDate date NOT NULL,
    Nights int NOT NULL CONSTRAINT CK_mp_LetterRequest_Nights CHECK (Nights BETWEEN 0 AND 60),
    Reason nvarchar(500) NOT NULL,
    Doctor nvarchar(120) NULL,
    Estimate decimal(12, 2) NOT NULL CONSTRAINT CK_mp_LetterRequest_Estimate CHECK (Estimate > 0),
    Phone nvarchar(30) NULL,
    LimitLeft decimal(14, 2) NULL,
    Status char(1) NOT NULL CONSTRAINT DF_mp_LetterRequest_Status DEFAULT 'S' CONSTRAINT CK_mp_LetterRequest_Status CHECK (Status IN ('S', 'V', 'I', 'D')),
    CaseNo nvarchar(15) NULL,
    CreatedAt datetime NOT NULL CONSTRAINT DF_mp_LetterRequest_Created DEFAULT GETDATE(),
    UpdatedAt datetime NOT NULL CONSTRAINT DF_mp_LetterRequest_Updated DEFAULT GETDATE()
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_mp_LetterRequest_Member' AND object_id = OBJECT_ID(N'memberportal.LetterRequest'))
    CREATE INDEX IX_mp_LetterRequest_Member ON memberportal.LetterRequest (MemberNo, CreatedAt);
GO
-- (A plain index: a filtered one would make every later write depend on the session's SET options.)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_mp_LetterRequest_Case' AND object_id = OBJECT_ID(N'memberportal.LetterRequest'))
    CREATE INDEX IX_mp_LetterRequest_Case ON memberportal.LetterRequest (CaseNo);
GO

-- What happened to a request. ByUser is NULL for the member; it is a staff user code otherwise and is never shown to the member.
IF OBJECT_ID(N'memberportal.LetterRequestEvent', N'U') IS NULL
CREATE TABLE memberportal.LetterRequestEvent
(
    EventId int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_mp_LetterRequestEvent PRIMARY KEY,
    RequestId int NOT NULL CONSTRAINT FK_mp_LetterRequestEvent_Request REFERENCES memberportal.LetterRequest (RequestId),
    Status char(1) NOT NULL,
    Note nvarchar(1000) NULL,
    ByUser nvarchar(50) NULL,
    At datetime NOT NULL CONSTRAINT DF_mp_LetterRequestEvent_At DEFAULT GETDATE()
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_mp_LetterRequestEvent_Request' AND object_id = OBJECT_ID(N'memberportal.LetterRequestEvent'))
    CREATE INDEX IX_mp_LetterRequestEvent_Request ON memberportal.LetterRequestEvent (RequestId, EventId);
GO

IF OBJECT_ID(N'memberportal.LetterRequestDocument', N'U') IS NULL
CREATE TABLE memberportal.LetterRequestDocument
(
    DocumentId int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_mp_LetterRequestDocument PRIMARY KEY,
    RequestId int NOT NULL CONSTRAINT FK_mp_LetterRequestDocument_Request REFERENCES memberportal.LetterRequest (RequestId),
    FileName nvarchar(150) NOT NULL,
    ContentType varchar(50) NOT NULL,
    Bytes int NOT NULL,
    Content varbinary(max) NOT NULL,
    UploadedAt datetime NOT NULL CONSTRAINT DF_mp_LetterRequestDocument_At DEFAULT GETDATE()
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_mp_LetterRequestDocument_Request' AND object_id = OBJECT_ID(N'memberportal.LetterRequestDocument'))
    CREATE INDEX IX_mp_LetterRequestDocument_Request ON memberportal.LetterRequestDocument (RequestId);
GO
