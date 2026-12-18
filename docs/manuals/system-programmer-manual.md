# StudyForge — System programmer manual

For the person who installs, configures and maintains a StudyForge installation: prerequisites, installation, configuration, the
database, the local AI model, administrator accounts, deployment-oriented settings, monitoring and security. Day-to-day operation is in the
[operator manual](operator-manual.md); every setting is listed in the [configuration reference](../configuration.md).

Commands are for macOS or Linux with bash or zsh, run from the repository root unless stated otherwise.

## Contents

1. [System overview](#1-system-overview)
2. [System requirements](#2-system-requirements)
3. [Installation](#3-installation)
4. [Configuration](#4-configuration)
5. [Database](#5-database)
6. [Local AI: Ollama and models](#6-local-ai-ollama-and-models)
7. [First administrator](#7-first-administrator)
8. [Deployment-oriented settings](#8-deployment-oriented-settings)
9. [Monitoring and maintenance](#9-monitoring-and-maintenance)
10. [Security-sensitive configuration](#10-security-sensitive-configuration)
11. [Troubleshooting](#11-troubleshooting)
12. [Uninstalling](#12-uninstalling)

## 1. System overview

| Component | Process | Port | Data |
|---|---|---|---|
| API (`StudyForge.Api`) | .NET 10 application | 5080 | SQLite database, upload folder |
| Document reader | Started by the API for each PDF or DOCX file, ends after it | – | none |
| Web app | Vite development server (or preview server), serving the React app and forwarding `/api` | 5173 (4173 for preview) | none |
| Ollama (optional) | Separate program, not started by StudyForge | 11434 | model files in Ollama's own folder |

All components run on the same computer. The browser connects to the web app only.

## 2. System requirements

| Resource | Minimum | Recommended | Notes |
|---|---|---|---|
| Operating system | macOS 14+ or a current 64-bit Linux | macOS on Apple silicon | Developed on macOS 27 (Apple M4); CI on Ubuntu. Windows: use WSL (not tested) |
| CPU | 64-bit, 4 cores | Apple silicon or a recent x86-64 | AI speed depends mostly on the GPU/Neural Engine and memory bandwidth |
| Memory | 4 GB without AI; 8 GB with `qwen3:4b` | 16 GB with `qwen3:8b` | The model uses about 4 GB (4B) or 6 GB (8B) while loaded |
| Disk | 1.5 GB (SDK caches, `node_modules`, build output) | + 5.2 GB (`qwen3:8b`), + 2.5 GB (`qwen3:4b`), + space for uploads (500 MB per student by default) and database copies | |
| Software | .NET SDK 10.0.100+ (`backend/global.json`), Node.js 24+ with npm, Git, bash | `sqlite3` command-line tool for online backups | |
| Network | Internet once: NuGet and npm packages, Ollama and models | None afterwards | |
| Browser | Current Chrome, Safari or Firefox | | JavaScript and cookies for `localhost` must be allowed |

Check the tools:

```bash
dotnet --version     # 10.0.100 or newer 10.0.x
node --version       # v24 or newer
git --version
```

## 3. Installation

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Node.js 24](https://nodejs.org/) (on macOS for
   example `brew install dotnet node`).
2. Get the source:

   ```bash
   git clone <repository URL> StudyForge
   cd StudyForge
   ```

3. Restore dependencies (needs the internet once):

   ```bash
   (cd backend && dotnet restore && dotnet tool restore)
   (cd frontend && npm ci)
   ```

4. Check the build (optional, about two minutes):

   ```bash
   (cd backend && dotnet build && dotnet test)
   (cd frontend && npm run lint && npm test && npm run build)
   ```

5. Start:

   ```bash
   ./scripts/run-dev.sh
   ```

   The first start creates `backend/src/StudyForge.Api/studyforge.db` and the `uploads` folder. Open http://localhost:5173 and register.
6. Optionally install Ollama and a model ([section 6](#6-local-ai-ollama-and-models)) and create an administrator
   ([section 7](#7-first-administrator)).

`scripts/run-dev.sh` installs the frontend packages itself when `frontend/node_modules` is missing, starts the API with the launch profile
`http` (environment `Development`, port 5080) and the Vite server (port 5173), and stops both on Ctrl+C or when either one exits.

## 4. Configuration

Settings are read from `backend/src/StudyForge.Api/appsettings.json`, then `appsettings.Development.json` (Development only), user secrets
(Development only), **environment variables** and command-line arguments. Use environment variables for anything specific to an
installation; never edit secrets into committed files.

| Purpose | Variables |
|---|---|
| Database file | `ConnectionStrings__Default` |
| Upload folder | `Storage__RootPath` |
| Token signing key (secret) | `Jwt__SigningKey` |
| First administrator | `SeedAdmin__Email`, `SeedAdmin__Password`, `SeedAdmin__DisplayName` |
| AI provider and model | `Ai__Provider`, `Ai__Ollama__BaseUrl`, `Ai__Ollama__Model`, `Ai__Ollama__Models__<n>__Name`, … |
| Limits | `Ai__DailyCardQuota`, `Ai__MaxCardsPerJob`, `Documents__MaxStorageMbPerStudent`, `Review__NewCardsPerDay`, … |
| Logging | `Logging__LogLevel__Default`, … |

For a permanent local configuration put the variables in a file outside the repository and load it before starting, e.g.
`set -a; . ~/.config/studyforge.env; set +a; ./scripts/run-dev.sh` with lines such as `Review__NewCardsPerDay=30`. Keep that file
readable only by you (`chmod 600`) if it holds secrets.

Invalid values stop the API at start with a message naming the setting. The full list with defaults and allowed ranges is in the
[configuration reference](../configuration.md).

## 5. Database

### 5.1 Location and files

| File | Purpose |
|---|---|
| `studyforge.db` | The database (SQLite, WAL journal) |
| `studyforge.db-wal`, `studyforge.db-shm` | Journal; belong to the database and must be copied with it |
| `studyforge.db.lock` | Exists while a server is starting; stops a second server on the same database |
| `studyforge.db.migrating` | Exists only during a schema update; names the copy to restore after a crash |
| `studyforge-backup-<UTC time>-<last migration>.db` | Copy made before each schema update; never deleted automatically |

Default location: `backend/src/StudyForge.Api/` (relative `Data Source` is resolved against the working directory, and `dotnet run` uses the
project folder). To keep data elsewhere use an absolute path:

```bash
export ConnectionStrings__Default="Data Source=/srv/studyforge/data/studyforge.db"
export Storage__RootPath="/srv/studyforge/data/uploads"
```

There is no database server to install. PostgreSQL is not supported in this version.

### 5.2 Migrations

The schema is created and updated automatically at every start (`Database:MigrateOnStartup=true`). The process:

1. Take the `.lock` file; refuse to start if another server holds it.
2. If a `.migrating` marker exists (the program died during an update), restore the copy it names.
3. Refuse a database that has a migration this program does not know (a newer version).
4. For an existing database with pending migrations: copy it, write the marker, apply the migrations, check foreign keys, remove the marker.
   On failure the copy is put back and the start stops with a message naming it.
5. Switch on the WAL journal.

Nothing needs to be done by hand. Migrations included: `InitialCreate`, `AddIdentityAndRefreshTokens`, `AddDecksAndCards`, `AddReviews`,
`AddDocuments`, `AddGeneration`, `AddQuizzes`, `KeepReviewHistory`, `AddGroups`, `AddAuditLog`, `KeepQuizResultsAndMarkImports`.

To list what a database has (read-only):

```bash
sqlite3 backend/src/StudyForge.Api/studyforge.db "SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId;"
```

### 5.3 Backup

All data is the database (three files) plus the upload folder. If somebody uses two-factor sign-in, also copy `~/.aspnet/DataProtection-Keys`, but keep it in
another place than the backup: it decrypts their app keys.

**Offline backup** (recommended, server stopped):

```bash
BACKUP="../studyforge-backup-$(date +%Y-%m-%d-%H%M%S)"
mkdir -p "$BACKUP"
cp backend/src/StudyForge.Api/studyforge.db* "$BACKUP"/
[ -d backend/src/StudyForge.Api/uploads ] && cp -R backend/src/StudyForge.Api/uploads "$BACKUP"/
```

**Online backup** (server running): SQLite's backup command takes a consistent copy even while the server writes:

```bash
BACKUP="../studyforge-backup-$(date +%Y-%m-%d-%H%M%S)"
mkdir -p "$BACKUP"
sqlite3 backend/src/StudyForge.Api/studyforge.db ".backup '$BACKUP/studyforge.db'"
[ -d backend/src/StudyForge.Api/uploads ] && cp -R backend/src/StudyForge.Api/uploads "$BACKUP"/
```

A file uploaded during the copy may be missing from the backup; its material then reports *The uploaded file is missing* after a restore.

Check a backup:

```bash
sqlite3 "$BACKUP/studyforge.db" "PRAGMA integrity_check;"   # prints: ok
```

Backups contain personal data (emails, password hashes, lecture texts): store them where only you can read them.

### 5.4 Restore

Stop the server, then:

```bash
rm -f backend/src/StudyForge.Api/studyforge.db backend/src/StudyForge.Api/studyforge.db-wal backend/src/StudyForge.Api/studyforge.db-shm
rm -rf backend/src/StudyForge.Api/uploads
cp "$BACKUP"/studyforge.db* backend/src/StudyForge.Api/
[ -d "$BACKUP"/uploads ] && cp -R "$BACKUP"/uploads backend/src/StudyForge.Api/
./scripts/run-dev.sh
```

Delete the `-wal` and `-shm` files of the current database before copying: a stale journal must never be combined with another database
file. A backup made by an older version is migrated at the start (after its own safety copy).

### 5.5 Recovery

| Situation | Action |
|---|---|
| Server killed during a schema update | Start again; the copy is restored and the update repeated |
| Start refused: another server is starting | Make sure no other StudyForge uses the database (`lsof -nP -iTCP:5080`); a `.lock` file left by a dead process is released by the operating system and needs no action |
| Start refused: database newer than the program | Run the matching or newer version, or restore an older backup |
| Database damaged (integrity check fails) | Restore the newest backup; the `studyforge-backup-*.db` copies are also complete databases |

## 6. Local AI: Ollama and models

StudyForge talks to [Ollama](https://ollama.com) over HTTP at `http://127.0.0.1:11434`. It never starts Ollama and never downloads models.

### 6.1 Install

| System | Command |
|---|---|
| macOS | `brew install ollama`, or the app from [ollama.com/download](https://ollama.com/download) |
| Linux | the install script from [ollama.com/download](https://ollama.com/download) (sets up a system service) |
| Windows | the installer from the same page |

### 6.2 Start

```bash
OLLAMA_NO_CLOUD=1 ollama serve
```

`OLLAMA_NO_CLOUD=1` turns off Ollama's cloud features. Keep the terminal open, or run Ollama as a service (Linux) or as the macOS app
(set the variable for the app with `launchctl setenv OLLAMA_NO_CLOUD 1` before starting it). Check:

```bash
curl -s http://127.0.0.1:11434/api/version
```

### 6.3 Models

```bash
ollama pull qwen3:8b      # 5.2 GB, default, better cards
ollama pull qwen3:4b      # 2.5 GB, about twice as fast
ollama list               # both listed
```

| Model | Memory in use (8K context) | 20 cards, English manual² | Recommended for |
|---|---|---|---|
| `qwen3:8b` | about 6 GB | 111–129 s | 16 GB computers |
| `qwen3:4b` | about 4 GB | 72 s | 8 GB computers, or speed |

² Measured on a MacBook Pro M4 with 16 GB. Ukrainian text needs about 1.5× the tokens and takes longer.

StudyForge keeps one model in memory: when a student switches model, the other is unloaded. Ollama unloads the model after
`Ai:Ollama:KeepAlive` (5 minutes) without work.

### 6.4 Configuration

| Goal | Setting |
|---|---|
| Use only `qwen3:4b` by default | `Ai__Ollama__Model=qwen3:4b` |
| Offer another local model | add an entry to `Ai:Ollama:Models` (name, label, description, seconds per card) in a local settings file, and `ollama pull` it |
| Ollama on another port of this computer | `Ai__Ollama__BaseUrl=http://127.0.0.1:<port>` (only loopback addresses are accepted) |
| Slow computer | raise `Ai__Ollama__RequestTimeoutSeconds` (default 180) |
| No AI at all | `Ai__Provider=RuleBased` |
| Limit AI use | `Ai__DailyCardQuota` (per student and UTC day), `Ai__MaxCardsPerJob` |

Every request sends `num_ctx` (`Ai:Ollama:ContextTokens`, 8192) because Ollama's default context is smaller and it would cut long prompts
silently; StudyForge also checks the prompt length before sending. Thinking is switched off.

### 6.5 Optional paid provider (Claude)

Off by default and never used as a fallback. It sends lecture text to Anthropic's cloud service and costs money. It needs all three:
`Ai__Provider=Claude`, `Ai__Claude__Enabled=true` and `ANTHROPIC_API_KEY` in the environment of the API process. The key is read once at
start and never stored, logged or sent to the browser. Do not enable it where offline operation or privacy of lecture text is required.

### 6.6 When AI is unavailable

The application starts and works without Ollama. The Generate dialog shows that the AI is unavailable and offers rule-based cards; a job
that loses the model falls back to rules and records the reason; administrators see the status under **Admin → AI and usage**. Nothing has
to be restarted when Ollama comes back: **Check again** in the dialog picks it up.

## 7. First administrator

Roles cannot be changed in the application. Administrators are created at start from configuration, only for emails without an account.

1. Stop StudyForge.
2. Start it once with the two variables; this prompt keeps them out of files and shell history:

   ```bash
   (printf 'Admin email: ' && read -r SeedAdmin__Email && printf 'Admin password: ' && read -rs SeedAdmin__Password && echo && export SeedAdmin__Email SeedAdmin__Password && ./scripts/run-dev.sh)
   ```

3. The log shows that the administrator was created. Sign in with that email: the **Admin** link appears.
4. Later starts need neither variable.

Rules: the password follows the normal policy (8–128 characters, a letter and a digit) or the start stops; an email that already has an
account is never promoted (warning in the log) because anybody could have registered it. To add a second administrator or to replace a lost
password, repeat with **another** email. Keep at least two administrators.

## 8. Deployment-oriented settings

StudyForge is designed for one computer or a small trusted network. `run-dev.sh` uses the Development environment, which is fine for that.
For a stricter, production-like installation:

1. **Publish the API** and run it in the Production environment:

   ```bash
   (cd backend && dotnet publish src/StudyForge.Api -c Release -o ../dist/api)
   cd dist/api
   ASPNETCORE_ENVIRONMENT=Production \
   ASPNETCORE_URLS=http://127.0.0.1:5080 \
   Jwt__SigningKey="$(cat ~/.config/studyforge-jwt-key)" \
   ConnectionStrings__Default="Data Source=/srv/studyforge/data/studyforge.db" \
   Storage__RootPath=/srv/studyforge/data/uploads \
   dotnet StudyForge.Api.dll
   ```

   Production disables Swagger and the development CORS policy and requires `Jwt__SigningKey` (≥ 32 bytes, e.g. from
   `openssl rand -base64 48`, stored with `chmod 600`). A fixed key also keeps sessions valid across restarts.
2. **Build the web app** and serve it with the Vite preview server, which forwards `/api` like the dev server:

   ```bash
   (cd frontend && npm ci && npm run build && npm run preview -- --port 4173)
   ```

   Set `STUDYFORGE_API_URL` if the API is not at `http://localhost:5080`. Any other static web server works if it serves `frontend/dist`,
   answers unknown paths with `index.html` and forwards `/api/` to the API on the same origin (the refresh cookie is `SameSite=Strict`).
3. **Beyond one computer**: put a reverse proxy with HTTPS in front (the refresh cookie is marked `Secure` automatically on HTTPS requests),
   keep the API bound to `127.0.0.1`, and keep Ollama on the same machine as the API (only loopback addresses are accepted).
4. Run **one API instance per database**: the generation queue, the one-job-per-student rule and the migration lock assume it.
5. Keep `Database__MigrateOnStartup=true`.

`dist/` is ignored by Git.

## 9. Monitoring and maintenance

**Health**: `GET /api/health` answers `{"status":"Healthy","version":"1.0.0","checks":{"database":"Healthy"}}` (HTTP 200), or 503 when the
database is not reachable.

**Logs** go to the console of the API process (and of `run-dev.sh`). Useful lines: migrations applied and the copy made, administrator
seeded, documents failed with reason, generation fallbacks, unhandled exceptions with a `traceId` that also appears in the problem document
the browser received. Raise detail with `Logging__LogLevel__StudyForge=Debug`; show SQL with
`Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command=Information`.

**Administration pages** (signed in as administrator): accounts and blocking, AI provider status and installed models, generated cards,
tokens and time per day and model, system totals, audit log.

| Task | How often | How |
|---|---|---|
| Backup | daily, and before updates | [5.3](#53-backup) |
| Check free disk space | weekly | uploads, database copies, Ollama models |
| Delete old `studyforge-backup-*.db` copies | after a successful update | keep the newest; server stopped |
| Audit entries | automatic | deleted after `Audit:RetentionDays` (365) by a daily job |
| Expired refresh tokens | automatic | deleted by the same daily job |
| Update | when a new version exists | back up, stop, `git pull`, `./scripts/run-dev.sh` (restores packages, migrates the database) |
| Update Ollama and models | occasionally | `brew upgrade ollama`; `ollama pull <model>` again |

## 10. Security-sensitive configuration

| Item | Risk | Rule |
|---|---|---|
| `Jwt__SigningKey` | Whoever knows it can forge sessions | Random, ≥ 32 bytes, environment only, never committed; changing it signs everybody out |
| `SeedAdmin__Password` | Administrator takeover | Only for the seeding start; never in files or history (use the prompt above) |
| `ANTHROPIC_API_KEY` | Costs, lecture text leaves the computer | Leave unset unless the paid provider is wanted |
| `Ai__Ollama__BaseUrl` | Lecture text to another machine | Loopback only (enforced) |
| `ASPNETCORE_URLS` | Exposure to the network | Bind to `127.0.0.1` unless a reverse proxy with HTTPS is in front |
| Database and backups | Emails, password hashes, texts | File permissions for the service account only; encrypted disk |
| Upload folder | Students' documents | Same as the database; never serve it as static files |
| `ASPNETCORE_ENVIRONMENT=Development` | Swagger exposes the API description; random JWT key | Use Production for anything beyond one computer |
| Demonstration accounts | Public passwords | Only in `demo-data/`, never in a real database |

Built-in protections that need no configuration: password hashing and lockout, rate limits, refresh-token rotation with theft detection,
immediate blocking, per-user data isolation (somebody else's id answers 404), content-based upload checks, isolated document reader,
audit log without personal content, generic error answers. Details: [architecture](../architecture.md#security-boundaries-and-data-isolation)
and the [hardening report](../hardening-report.md).

## 11. Troubleshooting

See [troubleshooting](../troubleshooting.md): start-up errors, ports, Ollama and models, documents, database lock and migration recovery,
sign-in problems, import errors and browser caching.

## 12. Uninstalling

1. Stop StudyForge; back up the database and uploads if the data is still needed.
2. Delete the repository folder (it contains the database, uploads and `demo-data/` by default) and any external data folder you configured.
3. Optionally remove Ollama models (`ollama rm qwen3:8b qwen3:4b`) and Ollama itself.
