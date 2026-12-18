# StudyForge

StudyForge turns lecture material into flashcards and helps students remember them. Upload a PDF, Word file or text, let a **local AI
model** draft cards from it, check every draft against its source, then study on a **spaced-repetition** schedule, test yourself in
quizzes, follow your progress and share decks with a study group.

Everything runs on your own computer: no paid service, no account elsewhere and, after the one-time setup, no internet connection. Without
the AI model the application still works and can draft cards by fixed rules.

It was built as a university software-engineering project: a layered ASP.NET Core backend, a React single-page app, about 1500 automated
tests, and complete user and technical documentation.

![Dashboard with due cards, streak, retention and review calendar](docs/screenshots/dashboard.png)

## Contents

- [Features](#features)
- [Screenshots](#screenshots)
- [Architecture and technology](#architecture-and-technology)
- [Requirements](#requirements)
- [Quick start](#quick-start)
- [Local AI setup (Ollama)](#local-ai-setup-ollama)
- [Offline operation](#offline-operation)
- [Demonstration data](#demonstration-data)
- [First administrator](#first-administrator)
- [Configuration](#configuration)
- [Development](#development)
- [Database: migrations, backup and restore](#database-migrations-backup-and-restore)
- [Import and export](#import-and-export)
- [Security and privacy](#security-and-privacy)
- [Troubleshooting](#troubleshooting)
- [Known limitations](#known-limitations)
- [Documentation](#documentation)
- [Repository layout](#repository-layout)
- [AI-Assisted Development](#ai-assisted-development)
- [Licence](#licence)

## Features

- **Decks and cards**: basic question/answer, cloze (`{{c1::answer::hint}}`) and multiple-choice cards with a live preview; tags, search,
  archive, per-status counts.
- **Study materials**: upload PDF (with a text layer), DOCX, TXT or Markdown up to 10 MB, or paste text. The text is extracted in the
  background, cleaned and split into sections by headings. English and Ukrainian are supported.
- **Card generation**: a local model (Qwen3 8B or 4B through [Ollama](https://ollama.com)) writes drafts of all three kinds in the language of
  the text, with progress, waiting time and cancel. If the model is unavailable, rules take over and say why. Every card shows who wrote it:
  *AI · model*, *Rule-based* or *by hand*.
- **Draft review**: each generated card sits next to the passage it came from; accept, edit or reject one by one or all at once.
- **Spaced repetition**: SM-2 (or Leitner boxes) schedules each card; reveal with Space, grade with keys 1–4; every grade button shows the
  next interval; a daily limit of new cards.
- **Quizzes**: random questions from a deck, weighted towards weak cards; answers saved as you go; graded by fixed, explainable spelling rules
  (no AI); results with explanations and history.
- **Statistics**: due cards, streak, retention, study time, mastery, quiz accuracy, review calendar, weakest topics and per-deck figures in the
  student's own time zone.
- **Study groups**: join with a code, share decks read-only, copy them into your own library, weekly leaderboard.
- **Import and export**: decks as JSON or CSV (Excel-friendly), with a preview that lists every problem before anything is saved.
- **Administration**: accounts with search, blocking with immediate effect, per-account AI limits, AI status and usage, audit log.
- **Quality**: light and dark theme, usable from 375 px wide screens, keyboard operation, WCAG 2.2 AA checks, per-user data isolation.

## Screenshots

| | |
|---|---|
| ![Draft review: an AI-generated multiple-choice card beside its source passage](docs/screenshots/drafts.png) | ![Review session with the answer revealed and four grade buttons](docs/screenshots/review-answer.png) |
| Draft review with the source passage | Review session |
| ![Generation in progress: 4 of 10 cards, qwen3:8b, time left](docs/screenshots/generation-progress.png) | ![Statistics page with charts](docs/screenshots/statistics.png) |
| Card generation with a local model | Statistics |
| ![Dark theme review session](docs/screenshots/review-dark.png) | ![Administration: audit log](docs/screenshots/admin-audit.png) |
| Dark theme | Audit log |

All screenshots are in [`docs/screenshots/`](docs/screenshots/) and are used in the [user manual](docs/manuals/user-manual.md). They show
invented demonstration data.

## Architecture and technology

```mermaid
flowchart LR
    browser([Browser]) --> spa[React SPA<br/>Vite :5173]
    spa -- "/api (JSON, JWT)" --> api[ASP.NET Core API :5080]
    api --> db[(SQLite)]
    api --> files[/Uploads/]
    api --> reader[[Document reader process]]
    api -- loopback only --> ollama[Ollama + Qwen3]
```

| Area | Technology |
|---|---|
| Backend | C# / .NET 10, ASP.NET Core Web API (controllers), EF Core 10 with SQLite, ASP.NET Core Identity + JWT |
| Documents | PdfPig (PDF), Open XML SDK (DOCX), read in a separate, limited process |
| AI | Ollama with `qwen3:8b` (default) or `qwen3:4b` on the same computer; rule-based fallback; optional Anthropic Claude provider, **off** by default |
| Frontend | React 19, TypeScript 7 (strict), Vite 8, React Router, TanStack Query 5, Tailwind CSS 4, Recharts |
| Tests | xUnit, FluentAssertions 7, `WebApplicationFactory`; Vitest + Testing Library; oxlint |
| CI | GitHub Actions: build, lint and test of both parts |

The backend follows a clean architecture — `Api` → `Application` → `Domain`, with `Infrastructure` implementing the application's
interfaces — so the domain rules (card lifecycle, SM-2, chunking, grading) are free of frameworks and fully unit-tested. Details, state
machines and diagrams: [docs/architecture.md](docs/architecture.md).

## Requirements

| | Required | Notes |
|---|---|---|
| .NET SDK | 10.0.100 or a newer 10.0.x | pinned in `backend/global.json` |
| Node.js | 24 or newer, with npm | |
| Git, a POSIX shell | bash or zsh | the start scripts are bash |
| Ollama | optional | for AI cards; see [below](#local-ai-setup-ollama) |
| Memory | 8 GB; 16 GB for `qwen3:8b` | the app alone needs little |
| Disk | ~1 GB for dependencies, + 5.2 GB (`qwen3:8b`) and/or 2.5 GB (`qwen3:4b`) | |

No database server and no Docker are needed: the data is a SQLite file.

**Platforms.** Developed and tested on macOS 27 (Apple silicon). CI builds and tests on Ubuntu Linux, where the scripts work as well. On
Windows use WSL, or start the two parts separately as shown under [Development](#development) (not tested). Browsers: current Chrome,
Safari and Firefox (their engines were tested at 1280 and 375 px, light and dark).

## Quick start

```bash
git clone <repository URL> StudyForge
cd StudyForge
./scripts/run-dev.sh
```

The first start downloads NuGet and npm packages (internet needed once), creates the database
`backend/src/StudyForge.Api/studyforge.db` and starts both servers (EF Core's warnings that some migration steps "cannot be executed in a
transaction" are expected). Then open **http://localhost:5173**, choose **Sign up** and create an
account. Ctrl+C in the terminal stops both servers.

| What | Address |
|---|---|
| Web app | http://localhost:5173 |
| API | http://localhost:5080/api |
| Health check | http://localhost:5080/api/health |
| Swagger UI (Development) | http://localhost:5080/swagger |

To see the application filled with data straight away, use the [demonstration](#demonstration-data) instead.

## Local AI setup (Ollama)

AI is optional. Once, with an internet connection:

1. Install Ollama — macOS: `brew install ollama` (or the app from [ollama.com/download](https://ollama.com/download)); Linux: the install
   script from the same page; Windows: the installer from the same page.
2. Start it, with Ollama's cloud features switched off:

   ```bash
   OLLAMA_NO_CLOUD=1 ollama serve
   ```

3. In a second terminal, download one or both models:

   ```bash
   ollama pull qwen3:8b
   ollama pull qwen3:4b
   ```

4. Check: `ollama list` shows the models. In StudyForge open a deck → **Materials** → **Generate cards**: the dialog shows "AI model" with the
   installed models. Administrators see the same under **Admin → AI and usage**.

| Model | Download | Memory in use | 10 cards, English / Ukrainian¹ | Choose it for |
|---|---|---|---|---|
| `qwen3:8b` (default) | 5.2 GB | about 6 GB | about 50 s / 90 s | better cards |
| `qwen3:4b` | 2.5 GB | about 4 GB | about 25 s / 55 s | speed, or 8 GB of memory |

¹ Measured on a MacBook Pro M4 with 16 GB. The first request loads the model (10–20 s); it is unloaded after 5 minutes without work, and only one
model is kept in memory.

StudyForge never starts Ollama, never downloads models, accepts Ollama only at an address of this computer and refuses cloud models.
Model choice and limits are configurable: [configuration reference](docs/configuration.md#card-generation-ai). Every generated card is a
draft until a student accepts it, because a small model makes mistakes.

## Offline operation

After the first start (packages restored) and the model download, StudyForge needs no network: build, tests, start, document reading, AI
generation, reviews and statistics were checked with Wi-Fi switched off. Keep in mind:

- Do the first `./scripts/run-dev.sh` (or `dotnet restore` and `npm ci`) while online.
- Pull the models while online; `OLLAMA_NO_CLOUD=1` keeps Ollama local.
- Leave `Ai:Provider` at `Ollama` or `RuleBased`; the optional Claude provider is the only part that would use the internet, and it is off.

## Demonstration data

```bash
./scripts/run-demo.sh            # first start creates the data
./scripts/run-demo.sh --reset    # throw it away and create it again, e.g. before a presentation
```

The script fills a separate database in `demo-data/` (your normal database is never touched) and starts the same servers. Data is relative
to today, so it always looks fresh:

| Account | Password | Has |
|---|---|---|
| `student@demo.test` | `demo-pass-42` | decks in English and Ukrainian, a month of reviews, quizzes, a study group |
| `friend@demo.test` | `demo-pass-42` | owns the group and shares a deck |
| `admin@demo.test` | `demo-pass-42` | administration |

These are public demonstration values; never use them for real accounts. The demonstration does not need AI: without Ollama the Generate
dialog offers rule-based cards. For a live AI demonstration start Ollama first and generate one or two cards beforehand to load the model.
Sample lecture files are in [`samples/`](samples/README.md).

## First administrator

Administrators are created only from the server's configuration, never in the app. Stop StudyForge, then start it once like this; it asks
for the email and password so that they end up neither in a file nor in the shell history:

```bash
(printf 'Admin email: ' && read -r SeedAdmin__Email && printf 'Admin password: ' && read -rs SeedAdmin__Password && echo && export SeedAdmin__Email SeedAdmin__Password && ./scripts/run-dev.sh)
```

- Use an email that has **no** account yet; an existing account is never promoted (the server logs a warning).
- The password needs 8–128 characters with a letter and a digit, otherwise the server does not start. There is no password reset: keep it in a
  password manager.
- After the first sign-in turn on two-factor sign-in under **Account**: the administration stays closed without it.
- Later starts need neither value. To add another administrator, repeat with another email.

## Configuration

Settings come from `backend/src/StudyForge.Api/appsettings.json` and can be overridden by environment variables (`:` becomes `__`). The most
used ones:

| Variable | Default | Purpose |
|---|---|---|
| `Jwt__SigningKey` | random per start in Development | **Secret**, ≥ 32 bytes; required outside Development |
| `SeedAdmin__Email`, `SeedAdmin__Password` | – | create the first administrator |
| `ConnectionStrings__Default` | `Data Source=studyforge.db` | SQLite file |
| `Storage__RootPath` | `uploads` | folder for uploaded files |
| `Ai__Provider` | `Ollama` | `Ollama`, `RuleBased` or `Claude` |
| `Ai__Ollama__Model` | `qwen3:8b` | default model; `Ai__Ollama__Models__*` lists the choices |
| `Ai__DailyCardQuota` | `200` | AI cards per student and UTC day |
| `Review__Scheduler` | `Sm2` | `Sm2` or `Leitner` |
| `Review__NewCardsPerDay` | `20` | new cards per student and day |

Every setting, its range and its effect: [docs/configuration.md](docs/configuration.md). Never commit secrets; pass them as environment
variables or with `dotnet user-secrets`.

## Development

```bash
# Backend: restore, build, test (no AI, no network needed after restore)
cd backend
dotnet build
dotnet test

# Frontend: install, lint, test, production build
cd ../frontend
npm ci
npm run lint
npm test
npm run build
```

Run the parts separately, each in its own terminal, from the repository root:

```bash
cd backend && dotnet run --project src/StudyForge.Api --launch-profile http
```

```bash
cd frontend && npm run dev
```

Tests never call Ollama or Claude: model services are replaced by stubs. CI runs the same commands on every push. Architecture, conventions
and how to extend the system: [programmer manual](docs/manuals/programmer-manual.md).

## Database: migrations, backup and restore

**Migrations** are applied automatically when the API starts. Before an existing database is changed, the server copies it to
`studyforge-backup-<time>-<version>.db` next to it; if the update fails or the program dies in the middle, the copy is put back at once or at
the next start. A database made by a newer version is refused. Copies are not deleted automatically.

To add a migration (EF Core CLI is a local tool; point it at a scratch database so it never touches real data):

```bash
cd backend
dotnet tool restore
ConnectionStrings__Default="Data Source=/tmp/studyforge-ef.db" dotnet ef migrations add <Name> \
  --project src/StudyForge.Infrastructure --startup-project src/StudyForge.Api --output-dir Persistence/Migrations
```

**Backup.** All data is in the database file (with its `-wal` and `-shm` companions) and the upload folder, both in
`backend/src/StudyForge.Api` by default. Stop StudyForge (Ctrl+C), then from the repository root:

```bash
BACKUP="../studyforge-backup-$(date +%Y-%m-%d-%H%M%S)"   # next to the repository folder
mkdir -p "$BACKUP"
cp backend/src/StudyForge.Api/studyforge.db* "$BACKUP"/
[ -d backend/src/StudyForge.Api/uploads ] && cp -R backend/src/StudyForge.Api/uploads "$BACKUP"/
ls -l "$BACKUP"
```

**Restore.** Stop StudyForge, then (with `BACKUP` set to the folder to restore):

```bash
rm -f backend/src/StudyForge.Api/studyforge.db backend/src/StudyForge.Api/studyforge.db-wal backend/src/StudyForge.Api/studyforge.db-shm
rm -rf backend/src/StudyForge.Api/uploads
cp "$BACKUP"/studyforge.db* backend/src/StudyForge.Api/
[ -d "$BACKUP"/uploads ] && cp -R "$BACKUP"/uploads backend/src/StudyForge.Api/
```

Start StudyForge again. Restoring a backup from an older version is fine: it is migrated at the start. More, including a backup while the
server runs: [operator manual](docs/manuals/operator-manual.md#6-backup-and-restoration).

## Import and export

On a deck, **Import / export** downloads the deck as **JSON** (complete: title, subject, tags, all card kinds, explanations, draft and
suspended state, who wrote each card) or **CSV** (cards only; opens in Excel). **Import** on the decks list or a deck reads `.json` or `.csv`
files up to 5 MB and 2000 cards. The file is checked first: you see how many cards can be imported, which are duplicates and what is wrong
with each bad row; nothing is saved until you confirm. Learning progress, materials and personal data are never exported. CSV columns and
rules: [user manual](docs/manuals/user-manual.md#13-import-and-export).

## Security and privacy

- Passwords are hashed by ASP.NET Core Identity; 5 wrong attempts lock an account for 15 minutes; sign-in is rate-limited.
- Short-lived access tokens are kept only in memory; the rotating refresh token is an `HttpOnly`, `SameSite=Strict` cookie, stored as a hash.
  Reuse of an old refresh token ends all sessions. Blocking an account ends its sessions immediately.
- Every deck, card, material, quiz and job is private to its owner; other ids answer 404. Shared decks expose accepted cards only.
  Administrators manage accounts but cannot read students' decks.
- Uploads are checked by content, stored under server-generated names, and PDF/DOCX files are parsed in a separate process with time and
  memory limits, so a hostile file cannot take the server down.
- Lecture text never leaves the computer: Ollama is accepted only at a loopback address, cloud models are refused, and the optional Claude
  provider needs an explicit switch plus a key in the environment.
- The audit log and the server log contain ids, never passwords, tokens, lecture text or card text.
- What was tested, found and fixed: [docs/hardening-report.md](docs/hardening-report.md).

This is designed for one computer or a trusted local network. Exposing it to the internet would need HTTPS, a fixed signing key and a
reverse proxy; see the [system programmer manual](docs/manuals/system-programmer-manual.md#8-deployment-oriented-settings).

## Troubleshooting

| Problem | First thing to try |
|---|---|
| Port 5080 or 5173 already in use | `lsof -nP -iTCP:5080 -iTCP:5173 -sTCP:LISTEN`, stop the other StudyForge |
| "Ollama is not running" in the Generate dialog | `OLLAMA_NO_CLOUD=1 ollama serve`, then "Check again" |
| Model "Not installed" | `ollama pull qwen3:8b` |
| PDF fails with "no text layer" | Scanned PDF; use one with selectable text |
| No Admin link | [Create an administrator](#first-administrator) |
| Odd behaviour after updating | Restart `run-dev.sh`, reload the page bypassing the cache |

Full list with causes: [docs/troubleshooting.md](docs/troubleshooting.md).

## Known limitations

- No password reset; a lost administrator password is replaced by seeding another administrator.
- Scanned PDFs (no text layer) are not supported; DOCX headings are recognised only through heading styles.
- A small local model makes factual mistakes and spelling errors; every draft must be read. Short texts give fewer cards than requested;
  20 cards from a dense Ukrainian text can take more than 5 minutes with `qwen3:8b`.
- Rule-based generation only finds definitions and writes no multiple-choice questions.
- Typed quiz answers are compared by spelling: synonyms, abbreviations and another word order count as wrong.
- One generation at a time; one server per database; the review scheduler is a global setting.
- CSV export keeps no deck title, subject or tags; learning progress is never exported.
- A copied group deck is not updated from its source; group ownership cannot be transferred.
- Days of the AI limit, the group leaderboard and administration are UTC; everything a student sees as "today" uses the browser's time zone.

## Documentation

| Document | For |
|---|---|
| [User manual](docs/manuals/user-manual.md) | Students: every workflow with screenshots |
| [Operator manual](docs/manuals/operator-manual.md) | Running StudyForge day to day: start, stop, checks, blocking, backups, incidents |
| [System programmer manual](docs/manuals/system-programmer-manual.md) | Installing and configuring: requirements, Ollama, database, administrators, security settings |
| [Programmer manual](docs/manuals/programmer-manual.md) | Developers: source layout, design, conventions, tests, extending the system |
| [Architecture](docs/architecture.md) | Layers, components, state machines, processes (Mermaid diagrams) |
| [API guide](docs/api.md) | REST conventions, authentication, errors, endpoint overview |
| [Configuration reference](docs/configuration.md) | Every setting and environment variable |
| [Troubleshooting](docs/troubleshooting.md) | Symptoms, causes, remedies |
| [Hardening report](docs/hardening-report.md) | Tests, measurements, fixed defects, accepted limits |

## Repository layout

```
backend/     ASP.NET Core solution: Domain, Application, Infrastructure, Api + 4 test projects
frontend/    React + TypeScript + Vite single-page app
docs/        manuals, architecture, API guide, configuration, troubleshooting, screenshots
samples/     sample lecture files (PDF, DOCX, TXT) and invalid files, also used by the tests
scripts/     run-dev.sh (development), run-demo.sh (demonstration data)
.github/     CI workflow
```

## AI-Assisted Development

This project is developed with the help of [Claude Code](https://claude.com/claude-code), Anthropic's AI
coding assistant. It is used for scaffolding, writing and refactoring code and tests, and drafting
documentation. The author sets the requirements and design, reviews every change, runs the builds and
tests, and is responsible for the final result.

Separately, the application itself uses AI at run time to draft flashcards: a local open-weight model (Qwen3 through
Ollama) by default. Those drafts are always reviewed by the user before they are studied.

## Licence

The repository contains no licence file. Without one, the usual copyright rules apply and no rights to reuse the code are granted; ask the
author before reusing it. Third-party packages keep their own licences.
