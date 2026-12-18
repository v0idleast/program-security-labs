# Configuration reference

StudyForge is an ASP.NET Core application and reads its settings in this order, later sources winning:

1. `backend/src/StudyForge.Api/appsettings.json` (defaults, committed, no secrets)
2. `appsettings.Development.json` when `ASPNETCORE_ENVIRONMENT=Development`
3. [User secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) in Development (`dotnet user-secrets`)
4. **Environment variables**: the section separator `:` becomes a double underscore, e.g. `Ai:Ollama:Model` → `Ai__Ollama__Model`
5. Command-line arguments, e.g. `--Review:Scheduler=Leitner`

Invalid values stop the server at start with a message naming the setting. Never put secrets (signing key, passwords, API keys) into a
committed file; `appsettings.*.local.json` and `.env*` are ignored by Git for local use.

## Contents

- [Hosting](#hosting)
- [Database](#database)
- [Authentication and security](#authentication-and-security)
- [Encryption](#encryption)
- [First administrator](#first-administrator)
- [Reviews](#reviews)
- [Study materials and storage](#study-materials-and-storage)
- [Card generation (AI)](#card-generation-ai)
- [Audit log](#audit-log)
- [Logging](#logging)
- [Automatic backups](#automatic-backups)
- [Frontend](#frontend)
- [Demonstration data](#demonstration-data)

## Hosting

| Setting / variable | Default | Meaning |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Development` through `scripts/run-dev.sh`, otherwise `Production` | `Development` turns on Swagger, the CORS policy for the Vite server and a random JWT key when none is set |
| `ASPNETCORE_URLS` | `http://localhost:5080` (launch profile `http`) | Address the API listens on; keep it on `localhost`/`127.0.0.1` for a single-computer installation |
| `Cors:AllowedOrigins` | `["http://localhost:5173"]` in `appsettings.Development.json` | Browser origins allowed to call the API directly (Development only; the Vite proxy makes it unnecessary) |
| `AllowedHosts` | `*` | Host header filter of ASP.NET Core |

## Database

| Setting / variable | Default | Meaning |
|---|---|---|
| `ConnectionStrings:Default` / `ConnectionStrings__Default` | `Data Source=studyforge.db` | SQLite connection string. A relative file is resolved against the process's working directory; `dotnet run --project src/StudyForge.Api` uses the project folder, so the file is `backend/src/StudyForge.Api/studyforge.db`. Use an absolute path in any other setup |
| `Database:MigrateOnStartup` | `true` | Apply pending migrations at start, after copying the database. Keep it `true`; with `false` a new or older database is not usable |

The server creates the file, the `-wal`/`-shm` journal files, a `.lock` file while starting and, before every schema update,
`studyforge-backup-<UTC time>-<last migration>.db` next to the database. Copies are never deleted automatically. Only one server may use a
database at a time. PostgreSQL is not supported in this version.

## Authentication and security

| Setting / variable | Default | Meaning |
|---|---|---|
| `Jwt:SigningKey` / `Jwt__SigningKey` | none | **Secret.** HMAC-SHA256 key for access tokens, at least 32 bytes (UTF-8). Required outside Development; in Development a random key is made at each start, so access tokens of a previous run are refused and the web app refreshes them silently |
| `Jwt:Issuer`, `Jwt:Audience` | `StudyForge` | Values written into and checked in every token |
| `Jwt:AccessTokenMinutes` | `15` | Lifetime of an access token |
| `Jwt:RefreshTokenDays` | `7` | Lifetime of a refresh token (the session without activity) |
| `TwoFactor:RequiredForAdmins` | `true` | The administration opens only for administrators who signed in with a second factor. Switch it off only for demonstrations |
| `RateLimiting:CredentialsPerMinute` | `10` | Login, registration, password and two-factor requests per IP address and minute |
| `RateLimiting:JoinsPerMinute` | `10` | Attempts to join a group with a code, per student and minute |

Make a signing key, for example, with:

```bash
openssl rand -base64 48
```

Fixed security rules (not configurable): passwords 8–128 characters with a letter and a digit and not on the list of frequent ones, hashed by ASP.NET Core Identity; 5 wrong
passwords or codes lock an account for 15 minutes; refresh cookie `HttpOnly`, `SameSite=Strict`, path `/api/auth`, `Secure` over HTTPS.

## Encryption

| Setting | Default | Meaning |
|---|---|---|
| `Encryption:KeyFile` / `Encryption__KeyFile` | `~/.studyforge/master.key` | File with the master key for uploads, authenticator secrets and backups. Made at the first start, rights 0600. Keep it outside the data folder and keep a copy apart from the backups |

Details and commands: [cryptographic strategy](security/CRYPTOGRAPHY.md).

## First administrator

| Variable | Default | Meaning |
|---|---|---|
| `SeedAdmin__Email` | none | **Sensitive.** Email of an administrator created at start if no account has it |
| `SeedAdmin__Password` | none | **Secret.** Its password (same rules as every password; an invalid one stops the start) |
| `SeedAdmin__DisplayName` | `Administrator` | Shown name |

When both are set and the email has no account, the account is created with the role `Admin`. An existing account is never promoted (the
server logs a warning), because anybody could have registered that email. Set the values only for the start that creates the administrator.
The procedure is in the [system programmer manual](manuals/system-programmer-manual.md#7-first-administrator).

## Reviews

| Setting | Default | Meaning |
|---|---|---|
| `Review:Scheduler` | `Sm2` | `Sm2` or `Leitner`; applies to all students |
| `Review:NewCardsPerDay` | `20` | New cards a student starts per local day; `0` or more |
| `Review:MaxDueCards` | `200` | Most due cards in one review queue; more than `0` |

## Study materials and storage

| Setting | Default | Meaning |
|---|---|---|
| `Storage:RootPath` | `uploads` | Folder for uploaded files. A relative path is resolved against the API's content root (`backend/src/StudyForge.Api`) |
| `Documents:MaxStorageMbPerStudent` | `500` | Megabytes of uploaded files one student may keep |
| `Documents:MaxPdfPages` | `300` | PDFs with more pages fail with a message |
| `Documents:MaxTextCharacters` | `2000000` | Materials with more extracted characters fail |
| `Documents:MaxChunkTokens` | `1500` | Token budget of one section (at least 100) |
| `Documents:ProcessingTimeoutSeconds` | `120` | Time limit to read one material; the reader process is killed afterwards |
| `Documents:MaxProcessingAttempts` | `3` | Interrupted attempts (server stopped during extraction) before a material fails |
| `Documents:IdleSweepSeconds` | `30` | When idle, the worker looks this often for queued materials known only to the database |

Fixed limits: 10 MB per uploaded file; 20–200 000 characters of pasted text; accepted types PDF with a text layer, DOCX, TXT and Markdown
(UTF-8, UTF-16 or Windows-1251). The PDF/DOCX reader process gets at most 1.5 GB of managed memory and none of the server's environment
variables.

## Card generation (AI)

| Setting / variable | Default | Meaning |
|---|---|---|
| `Ai:Provider` | `Ollama` | `Ollama` (local model, rules as fallback), `RuleBased` (no AI at all) or `Claude` (optional paid service) |
| `Ai:DailyCardQuota` | `200` | AI cards per student and UTC day, unless an administrator set a limit for the account. Rule-based cards are not counted |
| `Ai:MaxCardsPerJob` | `30` | Most cards in one generation (1–100) |
| `Ai:MaxCardsPerRequest` | `5` | Most cards asked for in one model request (1–10) |
| `Ai:PassageTokens` | `800` | Neighbouring sections are merged into passages of about this size (at least 100) |
| `Ai:MaxAttempts` | `3` | Interruptions without progress before a job fails |
| `Ai:IdleSweepSeconds` | `30` | When idle, the worker looks this often for unfinished jobs |
| `Ai:Ollama:BaseUrl` | `http://127.0.0.1:11434` | Ollama address; **must be a loopback address** (`localhost`, `127.0.0.1`, `[::1]`), so lecture text never leaves the computer |
| `Ai:Ollama:Model` | `qwen3:8b` | Default model; always approved |
| `Ai:Ollama:Models` | `qwen3:8b`, `qwen3:4b` | Models students may choose. Each entry: `Name` (Ollama name with tag), `Label`, `Description`, `SecondsPerCardFast`, `SecondsPerCardSlow` (for the waiting-time estimate of English and Ukrainian text). Names ending in `-cloud` or `:cloud` are refused |
| `Ai:Ollama:ContextTokens` | `8192` | Context window sent with every request (`num_ctx`); Ollama's own default is smaller |
| `Ai:Ollama:MaxOutputTokens` | `2048` | Most answer tokens per request (at least 256) |
| `Ai:Ollama:RequestTimeoutSeconds` | `180` | Time limit of one request, including loading the model |
| `Ai:Ollama:KeepAlive` | `5m` | How long Ollama keeps the model in memory after a request (Ollama duration syntax) |
| `Ai:Claude:Enabled` | `false` | Must be `true` **and** `Ai:Provider=Claude` **and** `ANTHROPIC_API_KEY` set before anything is sent to the cloud |
| `Ai:Claude:Model` | `claude-opus-5-5` | Claude model id |
| `Ai:Claude:MaxOutputTokens` / `RequestTimeoutSeconds` | `8000` / `120` | Limits of one Claude request |
| `ANTHROPIC_API_KEY` | none | **Secret**, environment only. Read once at start; never stored, logged or sent to the browser |

With environment variables an array element is addressed by its index, e.g. `Ai__Ollama__Models__1__Name=qwen3:1.7b`. Elements are merged
with `appsettings.json` by index, so to *remove* a model edit a local settings file instead. A model that is approved but not installed is
shown as "not installed" and cannot be chosen.

Fixed behaviour: thinking is switched off (`think: false`), answers must follow a JSON schema, one request at a time, and the other model is
unloaded when a student switches models.

## Audit log

| Setting | Default | Meaning |
|---|---|---|
| `Audit:RetentionDays` | `365` | Entries older than this are deleted once a day; at least 30 |

## Logging

The console gets the standard log of ASP.NET Core, the files one JSON object per line
([fields and events](security/LOGGING_AND_RECOVERY.md#1-log)):

| Setting | Default | Meaning |
|---|---|---|
| `FileLog:Folder` | `logs` | Folder of the log files, relative to the API's content root; empty switches them off |
| `FileLog:RetentionDays` | `30` | Older files are deleted |
| `FileLog:MaxFileMegabytes` | `20` | A new file begins beyond this size |
| `Logging:LogLevel:Default` | `Information` | Least level that is written |
| `Logging:LogLevel:Microsoft.AspNetCore` | `Warning` | Messages of the framework |
| `Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command` | `Warning` | SQL statements (`Information` shows them) |
| `Monitoring:HealthUrl` | `http://localhost:5080/api/health` | Address that `--monitor` asks |

The application never logs passwords, tokens, emails, lecture text, card text or file names.

## Automatic backups

| Setting | Default | Meaning |
|---|---|---|
| `Backup:Folder` | empty (off) | Absolute path of the folder, best on another disk |
| `Backup:IntervalHours` | `24` | A new backup is made when the newest one is older |
| `Backup:KeepNewest`, `Backup:KeepWeeks` | `7`, `4` | Backups that are kept: the newest ones and one for each earlier week |

## Frontend

| Variable | Default | Meaning |
|---|---|---|
| `STUDYFORGE_API_URL` | `http://localhost:5080` | Where the Vite dev and preview servers forward `/api` |

The web app has no other configuration; the port 5173 is fixed (`strictPort`) so a second dev server in the same folder fails instead of
taking another port.

## Demonstration data

`scripts/run-demo.sh` sets for its own run:

| Variable | Value |
|---|---|
| `ConnectionStrings__Default` | `Data Source=<repository>/demo-data/studyforge-demo.db` |
| `Storage__RootPath` | `<repository>/demo-data/uploads` |
| `SeedAdmin__Email`, `SeedAdmin__Password` | removed (the demonstration has its own administrator) |

It runs the API once with `--seed-demo`, which fills an **empty** database (it refuses one with accounts) and exits, then starts the normal
development servers. `--reset` deletes `demo-data/` first. The data is generated relative to the current date, so streaks and due cards look
the same on every day. Accounts: `student@demo.test`, `friend@demo.test`, `admin@demo.test`, all with the password `demo-pass-42` — demonstration
values only, never use them on a real installation.
