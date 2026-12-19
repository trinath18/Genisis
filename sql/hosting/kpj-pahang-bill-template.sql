-- Fills in the bill template of KPJ PAHANG SPECIALIST HOSPITAL (KUANS): run on the main database of a server where the template was saved without its rules
-- (Upload Bill then says "not found" for everything). Run 790_bill_capture.sql (or genisis-main.sql) first.
-- Safe to run again: only a template that names no grand total is filled in; one is added when the hospital has none. Finished templates are not changed.
-- Tried on the sample bill 716581: 40,075.70, and the lines used add up to it.
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @rules nvarchar(max) = N'{"pageMarker":"SST Registration No","columns":["gross","net"],
"header":{"billNo":"Invoice","billDate":"Bill Date","glRef":"","admitted":"Adm Date","discharged":"Discharge Date","grandTotal":"TOTAL BILL AMOUNT"},
"lines":[
{"kind":"section","text":"HOSPITAL","field":"CLMServices"},
{"kind":"section","text":"CONSULTANT","field":"CLMPhysician"},
{"kind":"line","text":"*ROOM*","field":"CLMBoardAmt"},
{"kind":"line","text":"OPERATION THEATRE*","field":"CLMTheatre"},
{"kind":"line","text":"DISCOUNT (OT)*","field":"CLMTheatre"},
{"kind":"line","text":"DR * - ANAESTHETIST*","field":"CLMAna"},
{"kind":"line","text":"DR * - SURGERY*","field":"CLMSurgicalAmt"},
{"kind":"line","text":"SUB TOTAL*","field":null},
{"kind":"line","text":"TOTAL AMOUNT TO BE PAID*","field":null}]}';

BEGIN TRANSACTION;

UPDATE genisis.BillTemplate
SET Rules = @rules, LastUpdateUser = N'SETUP', LastUpdateDate = GETDATE()
WHERE HOSCode = N'KUANS' AND ISNULL(JSON_VALUE(Rules, '$.header.grandTotal'), N'') = N'';
PRINT CONCAT(@@ROWCOUNT, N' unfinished template(s) filled in.');

IF NOT EXISTS (SELECT 1 FROM genisis.BillTemplate WHERE HOSCode = N'KUANS') AND EXISTS (SELECT 1 FROM dbo.HOS WHERE HOSCode = N'KUANS')
BEGIN
    INSERT genisis.BillTemplate (HOSCode, Name, Active, Rules, LastUpdateUser, LastUpdateDate) VALUES (N'KUANS', N'KPJ Pahang invoice', 1, @rules, N'SETUP', GETDATE());
    PRINT N'Template added.';
END

COMMIT TRANSACTION;

SELECT TemplateId, Name, Active, JSON_VALUE(Rules, '$.header.grandTotal') AS GrandTotalLabel FROM genisis.BillTemplate WHERE HOSCode = N'KUANS';
