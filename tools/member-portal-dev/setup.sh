#!/bin/sh
# Loads the fictional databases and the member portal's scripts into an empty development SQL Server.
#   SQLCMD="docker exec -i member-sql /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P <password>" MEMBER_LOGIN_PASSWORD=<password> ./setup.sh
set -eu
cd "$(dirname "$0")"
: "${SQLCMD:?set SQLCMD to the sqlcmd command line, see the top of this file}"
: "${MEMBER_LOGIN_PASSWORD:?set MEMBER_LOGIN_PASSWORD to the password of the memberportal login}"
run() { $SQLCMD -b -I "$@"; }
run < dev-databases.sql
printf "IF SUSER_ID(N'memberportal') IS NULL CREATE LOGIN memberportal WITH PASSWORD = N'%s';\nGO\n" "$MEMBER_LOGIN_PASSWORD" | run
for f in 010_schema 020_auth 030_read 040_letters 050_staff grant-member-login; do
    echo "$f"
    run -d HISDB < "../../sql/member/$f.sql"
done
