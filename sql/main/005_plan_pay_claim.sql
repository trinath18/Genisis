-- Maintenance > Plan > Plan Code: two columns of our own on dbo.PLN. Whether members of the plan can pay a bill themselves and claim it back in the member web app, and
-- for how many days after the visit. NULL is a plan nobody has set yet. CISDB.dbo.PLN has the same two for clinic plans (sql/plan-pay-claim.sql in GenesisCISAPI).
IF COL_LENGTH(N'dbo.PLN', N'PLNPayClaimInd') IS NULL
    ALTER TABLE dbo.PLN ADD PLNPayClaimInd char(1) NULL CONSTRAINT CK_PLN_PayClaimInd CHECK (PLNPayClaimInd IN ('Y', 'N'));
IF COL_LENGTH(N'dbo.PLN', N'PLNPayClaimDays') IS NULL
    ALTER TABLE dbo.PLN ADD PLNPayClaimDays int NULL CONSTRAINT CK_PLN_PayClaimDays CHECK (PLNPayClaimDays BETWEEN 1 AND 3650);
GO
