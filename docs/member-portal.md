# Member portal

What members use to see their plan, their family, their claims and their guarantee letters, and to request a letter before a planned admission.

| Part | Where |
| --- | --- |
| App: one source for the browser, Android and iOS | `member-app/` (React, Vite, TypeScript, Capacitor) |
| Member API, which also serves the web app | `src/Genisis.MemberApi/` |
| Database: schema `memberportal` in HISDB | `sql/member/` |
| Staff side of the letter requests | `src/Genisis.Api/MemberPortal/`, `/api/case/member-letters` in the staff API; the screen is `src/features/case/memberLetters` in GenisisUI |
| Tests | `tests/Genisis.MemberApi.Tests/`, `tests/Genisis.Api.Tests/MemberLettersTests.cs`, `member-app/src/*.test.ts` |

The member API is a separate host on purpose. It faces the internet, holds no staff code, and signs in to SQL Server with its own login, which can run the `memberportal` procedures and nothing else.

## Run it on your machine

You need Docker, the .NET 8 SDK and Node 24.

```sh
docker run -d --name member-sql -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='<password>' -p 127.0.0.1:14333:1433 mcr.microsoft.com/mssql/server:2022-latest
SQLCMD="docker exec -i member-sql /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P <password>" \
  MEMBER_LOGIN_PASSWORD='<the password in src/Genisis.MemberApi/appsettings.Development.json>' tools/member-portal-dev/setup.sh
dotnet run --project src/Genisis.MemberApi        # http://localhost:5100
cd member-app && npm ci && npm run dev            # http://localhost:5173, passes /api to the member API
```

Sign in with member ID `ZZ2600204518`, date of birth 14 March 1986. In Development no email is sent: the code is in the member API's console. All people and claims in these databases are made up. The setup stops if the server already has a HISDB.

Database tests run when `MEMBER_TEST_DB` (connection string of the `memberportal` login) and `MEMBER_TEST_ADMIN` (an administrator) are set. Only ever point them at these fictional databases, as they delete all letter requests.

## Go live on the web

1. **Database.** Install the staff scripts first (`sql/README.md`). Then, in HISDB, run `sql/member/010` to `050` in order. Create the login `memberportal` with a password of your own, check the database names at the top of `grant-member-login.sql`, and run it. All files can be run again.
2. **Build.** `docker build -f Dockerfile.member -t genisis-member .` Without Docker: `cd member-app && npm ci && npm run build:web`, then `dotnet publish src/Genisis.MemberApi -c Release`. On Linux without the image, install `fonts-dejavu-core` for the PDFs.
3. **Settings**, as environment variables. The host does not start without the first four.

| Variable | Meaning |
| --- | --- |
| `ConnectionStrings__MainDb` | HISDB, with the `memberportal` login |
| `Auth__JwtKey` | Random secret of 32 characters or more. Not the staff API's. |
| `Email__Host`, `Email__From` | Mail server and sender of the sign-in codes. Also `Email__Port` (587), `Email__User`, `Email__Password`, `Email__Security` |
| `Portal__BrandName`, `Portal__SupportEmail`, `Portal__SupportPhone` | Name and contacts shown to members |
| `Portal__LetterValidDays` | Days a letter stays valid after the admission date. Empty by default, as HIS has no such rule; the app then shows no validity. |
| `Portal__TimeZone`, `Portal__Currency` | `Asia/Kuala_Lumpur`, `MYR` |
| `Proxy__TrustForwardedHeaders` | `true` when the host is only reachable through a proxy that sets `X-Forwarded-For`; the limits on sign-ins then count real visitors |

4. **HTTPS** is required: the session cookie is not sent without it.
5. **Try it** against a test copy of HISDB first, comparing a few members with the staff screens. The column meanings come from the SQL in this repository, not from a look at your live data.

## Release the phone apps

The same `member-app/` source is used; only `src/platform.ts` knows whether it runs on a phone. There the session is kept in the iOS Keychain or behind the Android Keystore, PDFs go to the share sheet, and Android's back button works. The member API must be live first.

1. In `member-app/capacitor.config.ts` set your `appId` and `appName`. The id is permanent after the first release.
2. Copy `.env.mobile.example` to `.env.mobile` and put the member API's https address in it.
3. Once: `npx cap add android` and `npx cap add ios`, and commit the two folders. In `android/app/src/main/AndroidManifest.xml` set `android:allowBackup="false"`.
4. For every release: `npm run build:mobile`, then `npx cap open android` (Android Studio) or `npx cap open ios` (Xcode, on a Mac), raise the version, sign and upload.
5. You also need icons and a splash screen, a Google Play and an Apple developer account, a privacy policy, and a demo sign-in for Apple's reviewers. Sign-in is by an emailed code, so give the demo membership a mailbox they can read.

The member API already accepts calls from the apps' own origins (`Cors:Origins`).

## How it works

**Sign-in.** Member ID and the principal member's date of birth, then a six-digit code sent to the email registered in HIS. The answer is the same whether or not the details match. A code works for 10 minutes and five tries; a member gets at most three in 15 minutes and ten a day. A web session lasts 12 hours, a phone session 30 days; signing out ends it on the server. Using an old refresh token again ends that session. To send codes by SMS, implement `ICodeSender` for your provider.

**One login for the family.** The principal signs in and sees everyone on the policy. Dependents have no login of their own.

**Claims** are HIS cases (`CAS`). Deleted cases are left out, and amounts show only from finished worksheets, with void versions left out. "Paid" needs the payment database.

**Letter requests** never issue a letter by themselves:

1. The member sends a request (`GLR-0000001`), with documents if they have any.
2. Staff read it, and ask a question, decline it, or register a case for it as they do for a hospital's call, and link that case to the request.
3. Staff issue the guarantee letter on the case as always. The member then sees the request as approved, with their copy of the letter.

Staff do this in GenisisUI under Case > Member Letter Requests, open to users with the Case > Registration right. The `wwwroot` committed in `src/Genisis.Api` must be rebuilt from GenisisUI before that screen is in the container image; `publish-win.ps1` builds it by itself.

| Staff endpoint (right 11, Case > Registration) | |
| --- | --- |
| `GET /api/case/member-letters?open=true&search=` | Requests still to be decided |
| `GET /api/case/member-letters/{requestNo}` | Request, history, documents |
| `GET /api/case/member-letters/{requestNo}/documents/{id}` | Download a document |
| `POST .../ask`, `POST .../decline` `{ note }` | The member reads the note |
| `PUT .../case` `{ caseNo }` | Link the case; it must be for the same member and patient |

Documents are checked by content (PDF, JPG or PNG, 5 MB, ten per request) but not scanned for viruses. Scan them on the staff side before opening if your policy asks for it.

## Not there yet

- **Clinic (outpatient plan) claims.** They are in CISDB, and this repository only shows three columns of `CISCas`. With the table's definition they can be added to `Me_Claims`.
- **Messages to members** when a request changes: no email or push yet. The app shows it when opened.
- **Malay or Chinese texts.** The app is in English.
