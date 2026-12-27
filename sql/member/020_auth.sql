SET QUOTED_IDENTIFIER, ANSI_NULLS ON;
GO
-- Member portal: sign-in. Every procedure is called by the member API only.

-- Starts a sign-in. Returns one row (where to send the code) only when the member number and the principal's date of birth match, the
-- member has an e-mail or mobile, and the sending limits are not reached; otherwise nothing. The API answers the caller the same way in
-- every case, so the answer never tells whether a member exists.
CREATE OR ALTER PROCEDURE memberportal.Auth_Start
    @challengeId uniqueidentifier, @memberNo nvarchar(15), @dob date, @codeHash binary(32), @minutes int, @clientIp varchar(45) = NULL,
    @maxPerQuarterHour int = 3, @maxPerDay int = 10
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @now datetime2(0) = SYSUTCDATETIME();
    DECLARE @member nvarchar(15), @name nvarchar(60), @email nvarchar(50), @mobile nvarchar(15);

    SELECT TOP (1) @member = RTRIM(m.MBMNumber), @name = RTRIM(m.MBMName), @email = NULLIF(LTRIM(RTRIM(t.MBMEmail)), N''), @mobile = NULLIF(LTRIM(RTRIM(t.MBMTelNoM)), N'')
    FROM dbo.MBM m
    LEFT JOIN dbo.MBMTwo t ON t.MBMNumber = m.MBMNumber
    WHERE m.MBMNumber = @memberNo AND m.MBMDOB >= @dob AND m.MBMDOB < DATEADD(day, 1, @dob)
      AND RTRIM(ISNULL(m.MBMDataStatus, N'A')) <> N'D' AND RTRIM(ISNULL(m.MBMStatus, N'')) <> N'D';
    IF @member IS NULL OR (@email IS NULL AND @mobile IS NULL) RETURN;

    BEGIN TRANSACTION;
        IF (SELECT COUNT(*) FROM memberportal.LoginCode WITH (UPDLOCK, HOLDLOCK) WHERE MemberNo = @member AND CreatedUtc > DATEADD(day, -1, @now)) >= @maxPerDay
           OR (SELECT COUNT(*) FROM memberportal.LoginCode WHERE MemberNo = @member AND CreatedUtc > DATEADD(minute, -15, @now)) >= @maxPerQuarterHour
        BEGIN
            COMMIT;
            RETURN;
        END
        -- a new code cancels the ones before it
        UPDATE memberportal.LoginCode SET ExpiresUtc = @now WHERE MemberNo = @member AND UsedUtc IS NULL AND ExpiresUtc > @now;
        INSERT memberportal.LoginCode (ChallengeId, MemberNo, CodeHash, CreatedUtc, ExpiresUtc, ClientIp)
        VALUES (@challengeId, @member, @codeHash, @now, DATEADD(minute, @minutes, @now), @clientIp);
    COMMIT;

    SELECT @member AS MemberNo, @name AS Name, @email AS Email, @mobile AS Mobile;
END
GO

-- Checks a code. Counts the attempt first, so parallel guesses cannot get past the limit. Returns the member number, or nothing.
CREATE OR ALTER PROCEDURE memberportal.Auth_Verify
    @challengeId uniqueidentifier, @codeHash binary(32), @maxAttempts int = 5
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @now datetime2(0) = SYSUTCDATETIME(), @matched nvarchar(15);
    UPDATE memberportal.LoginCode SET Attempts = Attempts + 1
    WHERE ChallengeId = @challengeId AND UsedUtc IS NULL AND ExpiresUtc > @now AND Attempts < @maxAttempts;
    IF @@ROWCOUNT = 0 RETURN;

    UPDATE memberportal.LoginCode SET UsedUtc = @now, @matched = MemberNo
    WHERE ChallengeId = @challengeId AND UsedUtc IS NULL AND CodeHash = @codeHash;
    IF @matched IS NOT NULL SELECT @matched AS MemberNo;
END
GO

-- Starts a session (a token family) after a good code, and clears out what expired long ago.
CREATE OR ALTER PROCEDURE memberportal.Auth_OpenSession
    @memberNo nvarchar(15), @familyId uniqueidentifier, @tokenHash binary(32), @client varchar(20), @expiresUtc datetime2(0)
AS
BEGIN
    SET NOCOUNT ON;
    INSERT memberportal.RefreshToken (TokenHash, FamilyId, MemberNo, Client, FamilyExpiresUtc) VALUES (@tokenHash, @familyId, @memberNo, @client, @expiresUtc);
    DELETE TOP (200) FROM memberportal.LoginCode WHERE CreatedUtc < DATEADD(day, -30, SYSUTCDATETIME());
    DELETE TOP (200) FROM memberportal.RefreshToken WHERE FamilyExpiresUtc < DATEADD(day, -30, SYSUTCDATETIME());
END
GO

-- Swaps a refresh token for a new one. A token used again long after it was swapped has been copied, so its whole family is ended.
-- The grace covers two tabs, or a phone that lost the answer to its first try.
CREATE OR ALTER PROCEDURE memberportal.Auth_Refresh
    @tokenHash binary(32), @newHash binary(32), @graceSeconds int = 30
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @now datetime2(3) = SYSUTCDATETIME(), @member nvarchar(15), @family uniqueidentifier, @client varchar(20), @expires datetime2(0), @replaced datetime2(3), @revoked datetime2(3);
    BEGIN TRANSACTION;
        SELECT @member = MemberNo, @family = FamilyId, @client = Client, @expires = FamilyExpiresUtc, @replaced = ReplacedUtc, @revoked = RevokedUtc
        FROM memberportal.RefreshToken WITH (UPDLOCK, HOLDLOCK) WHERE TokenHash = @tokenHash;
        IF @member IS NULL OR @revoked IS NOT NULL OR @expires <= @now BEGIN COMMIT; RETURN; END
        IF @replaced < DATEADD(second, -@graceSeconds, @now)
        BEGIN
            UPDATE memberportal.RefreshToken SET RevokedUtc = @now WHERE FamilyId = @family AND RevokedUtc IS NULL;
            COMMIT;
            RETURN;
        END
        -- a member deleted since the sign-in is signed out
        IF NOT EXISTS (SELECT 1 FROM dbo.MBM WHERE MBMNumber = @member AND RTRIM(ISNULL(MBMDataStatus, N'A')) <> N'D' AND RTRIM(ISNULL(MBMStatus, N'')) <> N'D')
        BEGIN COMMIT; RETURN; END
        UPDATE memberportal.RefreshToken SET ReplacedUtc = ISNULL(ReplacedUtc, @now) WHERE TokenHash = @tokenHash;
        INSERT memberportal.RefreshToken (TokenHash, FamilyId, MemberNo, Client, FamilyExpiresUtc) VALUES (@newHash, @family, @member, @client, @expires);
    COMMIT;
    SELECT @member AS MemberNo, @family AS FamilyId, @expires AS ExpiresUtc, @client AS Client;
END
GO

-- Signs out: ends the family the token belongs to.
CREATE OR ALTER PROCEDURE memberportal.Auth_SignOut
    @tokenHash binary(32)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE t SET RevokedUtc = SYSUTCDATETIME()
    FROM memberportal.RefreshToken t JOIN memberportal.RefreshToken k ON k.FamilyId = t.FamilyId
    WHERE k.TokenHash = @tokenHash AND t.RevokedUtc IS NULL;
END
GO
