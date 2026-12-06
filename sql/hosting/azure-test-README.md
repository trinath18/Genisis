# Azure test site: database scripts to run by hand

These scripts set up the **Azure test site's** main database (the trimmed copy, `HISDB_AZ` on the development machine). Run them yourself with
`sqlcmd` or SSMS. Each one is safe to run again. The two data scripts refuse to run on any database whose `dbo.PAY` does not hold exactly the
25 test payors, so they cannot change the full database (`HISDB`, 185 payors).

| # | Script | What it does | Changes data? |
|---|--------|--------------|---------------|
| 1 | `sql/main/760_maintenance_surgical_schedule.sql` | Replaces the Surgical Schedule procedures: Payor or Plan Code **00** lists all, for an audit review | No (procedures only) |
| 2 | `sql/hosting/azure-test-payor-names.sql` | Gives the 25 test payors made-up names (AC - AirCond Sdn Bhd … WK - Winter Clothings); keeps the real names in `genisis.PayRealNameBackup` | Yes: `dbo.PAY.PAYCompanyName` |
| 3 | `sql/hosting/azure-test-company-info.sql` | Creates `dbo.Company` (missing in the test database) with one row, **GENESIS1 ONE**, for Maintenance > Company Info | Yes: new table and row |

Script 1 is also part of `sql/genisis-main.sql`; running that whole file instead does the same (and more), but needs its first section checked
for your database names.

## Steps

1. **Back up first** (or check that a recent backup of the test database exists).
2. Open PowerShell on a machine that can reach the Azure SQL Server, and go to the API folder:

   ```powershell
   cd C:\Genesis\API
   ```

3. Set the server and database once (use the test site's names):

   ```powershell
   $server = '<azure-sql-server>'
   $db = '<test-main-database>'
   ```

4. Run the three scripts in order. With Windows sign-in use `-E`; with a SQL login use `-U <login>` instead of `-E` and sqlcmd asks for the password.

   ```powershell
   sqlcmd -S $server -d $db -E -C -b -i sql\main\760_maintenance_surgical_schedule.sql
   ```

   ```powershell
   sqlcmd -S $server -d $db -E -C -b -i sql\hosting\azure-test-payor-names.sql
   ```

   ```powershell
   sqlcmd -S $server -d $db -E -C -b -i sql\hosting\azure-test-company-info.sql
   ```

   Expected messages: script 2 prints `25 payor name(s) changed.` the first time (`0` after that); script 3 prints `dbo.Company created.` and
   `GENESIS1 ONE company row added.` the first time (or `Company name changed to GENESIS1 ONE.` if an earlier run added `GenesisOneOne`). A message starting `Not the Azure test database` means the wrong database was picked:
   nothing was changed.

5. **Check** (the API reads lists again after about 5 minutes; reload the page):
   * Maintenance > Surgical Schedule: Payor `00 - All`, Plan Code `00`, Search: no "plan not found" error (the list stays empty until
     `dbo.PLNSurgOperation` has rows).
   * Case > Case Workflow > Tracking: the Payor list shows the made-up names.
   * Maintenance > Company Info: Company Code `G11`, Company Name `GENESIS1 ONE`.

6. If the API runs with a least-privilege SQL login, the new procedure keeps its EXECUTE right (it is replaced, not dropped). Company Info
   needs read/write on `dbo.Company`, which `db_datareader` / `db_datawriter` already cover.

## Undo

* Real payor names back:

  ```powershell
  sqlcmd -S $server -d $db -E -C -b -Q "UPDATE p SET PAYCompanyName = b.PAYCompanyName FROM dbo.PAY p JOIN genisis.PayRealNameBackup b ON b.PAYCode = RTRIM(p.PAYCode)"
  ```

* Company table removed (Company Info goes back to "The Company table is not in this database"):

  ```powershell
  sqlcmd -S $server -d $db -E -C -b -Q "DROP TABLE dbo.Company"
  ```
