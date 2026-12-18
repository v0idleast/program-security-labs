# Architecture

How StudyForge is built: layers, components, data, state machines and the main processes. Diagrams use
[Mermaid](https://mermaid.js.org/) and are drawn from the implemented code. For the HTTP interface see the [API guide](api.md); for settings see the
[configuration reference](configuration.md).

## Contents

- [System context](#system-context)
- [Layers and dependency direction](#layers-and-dependency-direction)
- [Backend projects](#backend-projects)
- [Frontend](#frontend)
- [Authentication and sessions](#authentication-and-sessions)
- [Decks and the card hierarchy](#decks-and-the-card-hierarchy)
- [Card lifecycle](#card-lifecycle)
- [Spaced-repetition scheduling](#spaced-repetition-scheduling)
- [Study materials: extraction in an isolated process](#study-materials-extraction-in-an-isolated-process)
- [Card generation: local AI and rule-based fallback](#card-generation-local-ai-and-rule-based-fallback)
- [Quizzes and deterministic grading](#quizzes-and-deterministic-grading)
- [Groups and deck copies](#groups-and-deck-copies)
- [Statistics](#statistics)
- [Import and export](#import-and-export)
- [Administration and audit log](#administration-and-audit-log)
- [Background workers, recovery and the database](#background-workers-recovery-and-the-database)
- [Security boundaries and data isolation](#security-boundaries-and-data-isolation)
- [Data model](#data-model)

## System context

StudyForge runs on one computer. The browser talks only to the web application; the API talks to a SQLite file, a folder of uploaded
files and, optionally, a local Ollama server. Nothing needs the internet at run time.

```mermaid
flowchart LR
    student([Student]) -- browser --> spa[React web app<br/>Vite, port 5173]
    admin([Administrator]) -- browser --> spa
    spa -- "/api/* (JSON, JWT)" --> api[ASP.NET Core API<br/>port 5080]
    api --> db[(SQLite<br/>studyforge.db)]
    api --> files[/Upload folder/]
    api -- "PDF/DOCX file" --> reader[[Document reader<br/>child process]]
    api -- "HTTP, loopback only" --> ollama[Ollama<br/>qwen3:8b / qwen3:4b]
    api -. "optional, off by default" .-> claude[Anthropic API]
```

| Element | Responsibility |
|---|---|
| Web app | Single-page application; all server state through `/api/*`. In development Vite serves it and forwards `/api` to the API |
| API | Authentication, business rules, persistence, background work |
| SQLite | All data except uploaded files |
| Upload folder | Original PDF, DOCX and TXT files, under server-generated names |
| Document reader | The API's own executable started with a special argument; reads one PDF or DOCX file under time and memory limits |
| Ollama | Local language model server; StudyForge never starts it and never downloads models |
| Anthropic API | Optional paid provider; used only when explicitly configured |

## Layers and dependency direction

The backend follows a clean (layered) architecture. Dependencies point inwards: the domain knows nothing about databases, HTTP or AI providers.

```mermaid
flowchart TB
    Api["StudyForge.Api<br/>controllers, auth, OpenAPI, errors"] --> Application
    Api --> Infrastructure
    Infrastructure["StudyForge.Infrastructure<br/>EF Core, Identity, extractors, Ollama/Claude, storage, workers"] --> Application
    Application["StudyForge.Application<br/>use-case services, ports, DTOs"] --> Domain
    Infrastructure --> Domain
    Domain["StudyForge.Domain<br/>entities, state machines, algorithms"]
```

- **Domain** has no package references. Entities protect their invariants (private setters, state changes only through methods; an
  invalid change throws `InvalidStateTransitionException`).
- **Application** defines *ports* (interfaces such as `ICardGenerator`, `ITextExtractor`, `IFileStorage`, `IClock`, repositories) and the
  services that implement use cases. It references only the domain.
- **Infrastructure** implements the ports (adapters).
- **Api** wires everything together in `Program.cs`, exposes REST controllers and turns exceptions into RFC 7807 problem documents.

Time always comes from `IClock`; stored times are UTC.

## Backend projects

| Project | Main folders | Responsibility |
|---|---|---|
| `StudyForge.Domain` | `Cards`, `Decks`, `Documents`, `Generation`, `Quizzes`, `Reviews`, `Groups`, `Statistics`, `Auditing`, `Users`, `Exceptions`, `Common` | Entities, value objects, state machines, SM-2 and Leitner schedulers, text normaliser and chunker, cloze parser, answer checkers, quiz builder, rule-based definition finder |
| `StudyForge.Application` | `Auth`, `Decks`, `Cards`, `Reviews`, `Documents`, `Generation`, `Quizzes`, `Statistics`, `Groups`, `ImportExport`, `Admin`, `Auditing`, `Abstractions`, `Exceptions` | Services (`DeckService`, `CardService`, `ReviewService`, `DocumentService`, `GenerationService`, `QuizService`, `StatsService`, `GroupService`, `SharedDeckService`, `ImportExportService`, `AdminService`, `AuthService`), ports, request/response records, settings classes |
| `StudyForge.Infrastructure` | `Persistence` (DbContext, configurations, migrations, repositories, migration guard), `Identity`, `Documents`, `Generation`, `Storage`, `Demo`, `Time` | Adapters: SQLite through EF Core, ASP.NET Core Identity, PDF/DOCX/TXT extractors, document reader process, Ollama and Claude clients, rule-based generator, local file storage, background workers, demonstration data |
| `StudyForge.Api` | `Controllers`, `Auth`, `ErrorHandling`, `OpenApi`, `Configuration`, `Filters`, `Health` | 12 controllers (78 operations), JWT setup and token issuing, session check on every request, rate limits, global exception handler, Swagger, `/api/health` |

Tests: `StudyForge.Domain.Tests`, `StudyForge.Application.Tests`, `StudyForge.Infrastructure.Tests`, `StudyForge.Api.IntegrationTests` (the
real API in memory with an in-memory SQLite database). AI providers are always replaced by stubs.

## Frontend

React 19 with TypeScript (strict), Vite, Tailwind CSS 4, React Router, TanStack Query and Recharts.

```
frontend/src/
├── api/          one module per resource (decks.ts, cards.ts, reviews.ts, …); client.ts adds the token, refreshes it, parses problems
├── components/   reusable UI, grouped by feature (cards, documents, generation, review, quiz, stats, groups, transfer, admin, forms)
├── hooks/        useAuth, useTheme, usePaged, useQuizAutosave, …
├── lib/          pure functions with unit tests (validation, cloze preview, quiz helpers, statistics formatting, time zone, …)
├── pages/        one component per route; pages/admin for administration
├── router.tsx    routes; signed-in pages wrapped in RequireAuth, admin pages in an admin guard
├── main.tsx      entry point
└── styles/       Tailwind entry
```

- **Server state** lives in TanStack Query; components never call `fetch` directly.
- **Access token** is kept in memory only. On a 401 the client calls `/api/auth/refresh` once (the refresh cookie is sent automatically)
  and repeats the request; after a page reload the same call restores the session.
- **Time zone**: requests that count days send the browser's IANA time zone.
- **Polling**: material and generation status are polled every 1.5 s, and only while something is being processed.
- **Theme**: light or dark, stored in `localStorage`, otherwise the operating-system preference.
- **Routes**: `/`, `/login`, `/register`, `/account`, `/decks`, `/decks/:id` (tabs Cards · Materials · Drafts · Quizzes),
  `/decks/:id/cards/new`, `/decks/:id/cards/:cardId/edit`, `/review`, `/quizzes/:id`, `/statistics`, `/groups`, `/groups/:id`,
  `/groups/:id/decks/:deckId`, `/admin/users`, `/admin/ai`, `/admin/audit`.

## Authentication and sessions

ASP.NET Core Identity stores accounts and hashes passwords (PBKDF2 with salt). The API issues a short-lived JWT access token and a
long-lived refresh token.

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser (SPA)
    participant A as API
    participant D as Database
    B->>A: POST /api/auth/login {email, password}
    A->>D: check password, lockout, blocked flag
    A->>D: store SHA-256 hash of new refresh token
    A-->>B: 200 {accessToken, user} + Set-Cookie refresh (HttpOnly, SameSite=Strict, Path=/api/auth)
    B->>A: GET /api/decks (Authorization: Bearer access token)
    A->>D: session stamp in token = account's stamp, account not blocked?
    A-->>B: 200 decks
    Note over B,A: 15 minutes later the access token has expired
    B->>A: GET /api/decks
    A-->>B: 401
    B->>A: POST /api/auth/refresh (cookie)
    A->>D: old token → revoked, replaced by new one
    A-->>B: 200 {new access token} + new cookie
    B->>A: GET /api/decks (new token)
    A-->>B: 200
```

Refresh-token states:

```mermaid
stateDiagram-v2
    [*] --> Active : sign-in, registration or rotation
    Active --> Revoked : rotated by /refresh
    Active --> Revoked : sign-out, account blocked
    Active --> Expired : after Jwt:RefreshTokenDays
    Revoked --> [*]
    Expired --> [*]
    note right of Revoked
        Presenting a revoked token revokes every session of the user
        (the token was copied), except within 30 s of its rotation,
        when two tabs refreshed at the same moment.
    end note
```

- A token row can be revoked only once, so the same token used twice at the same moment yields one session.
- Every authenticated request checks the account: the access token carries a *session stamp* that changes when the account is blocked or
  unblocked, so blocking ends all sessions immediately and old tokens stay invalid after unblocking.
- With a second factor (`TwoFactorAuth`) the right password gives only a signed challenge; the session starts after the code. The access token then
  carries the claim `2fa`, which the administration needs. Decisions: [access control](security/ACCESS_CONTROL.md).
- Five wrong passwords or codes lock the account for 15 minutes. Login and registration are rate-limited per IP address.
- Every controller action requires authentication unless it is explicitly marked anonymous (only `register`, `login`, `login/two-factor`, `refresh`, `logout`).
- Without `Jwt:SigningKey`, the Development environment generates a random key per start (existing pages refresh silently); every other
  environment refuses to start.

## Decks and the card hierarchy

A deck belongs to one student. Cards are stored in one table (`Cards`, table-per-hierarchy with discriminator `Kind`).

```mermaid
classDiagram
    class Entity { <<abstract>> +Guid Id }
    class AuditableEntity { <<abstract>> +CreatedAt +UpdatedAt }
    class Deck { +OwnerId +Title +Subject +Tags +IsArchived +IsCopy +SourceDeckId +Archive() +Unarchive() }
    class Card {
        <<abstract>>
        +DeckId +ChunkId +Status +Origin +Provider +Model +IsImported +Explanation
        +Accept() +Reject() +Suspend() +Unsuspend() +RecordReview()
        +CreateQuizQuestion() +CopyTo()
    }
    class BasicCard { +Question +Answer }
    class ClozeCard { +Text }
    class MultipleChoiceCard { +Question +Options +CorrectIndex }
    class ClozeText { +Gaps +Parse() }
    Entity <|-- AuditableEntity
    AuditableEntity <|-- Deck
    AuditableEntity <|-- Card
    Card <|-- BasicCard
    Card <|-- ClozeCard
    Card <|-- MultipleChoiceCard
    ClozeCard ..> ClozeText : parses
    Deck "1" o-- "*" Card
```

- Cloze text uses `{{c1::answer}}` or `{{c1::answer::hint}}`; `ClozeText` validates and renders it.
- `Origin` is `Manual`, `Ai` or `Rule`; `Provider`/`Model` record which AI model wrote a card, for life. `IsImported` marks provenance that
  only a file claims.
- Requests use a polymorphic `content` object (`kind`: `Basic`, `Cloze`, `MultipleChoice`); each content type creates or edits its own card
  subclass.
- An archived deck is read-only: changing it or its cards answers 409.

## Card lifecycle

```mermaid
stateDiagram-v2
    [*] --> Draft : generated, or imported as draft
    [*] --> New : written by hand, imported, copied
    Draft --> New : accept
    Draft --> Rejected : reject
    New --> Learning : first review
    Learning --> Learning : review, interval < 21 d
    Learning --> Mature : review, interval ≥ 21 d
    Mature --> Mature : review, interval ≥ 21 d
    Mature --> Learning : lapse (grade < 3)
    New --> Suspended : suspend
    Learning --> Suspended : suspend
    Mature --> Suspended : suspend
    Suspended --> New : unsuspend (state before)
    Suspended --> Learning : unsuspend (state before)
    Suspended --> Mature : unsuspend (state before)
    Rejected --> [*]
```

Only New, Learning and Mature cards of active decks are reviewed and used in quizzes. Rejected cards cannot be edited. Any card can be
deleted; what remains afterwards is described under [Statistics](#statistics).

## Spaced-repetition scheduling

`ReviewService` uses one `IReviewScheduler`, chosen at start from `Review:Scheduler`:

```mermaid
classDiagram
    class IReviewScheduler { <<interface>> +Kind +Schedule(SchedulingState, ReviewGrade) SchedulingState }
    class Sm2Scheduler
    class LeitnerScheduler
    class SchedulingState { +EaseFactor +IntervalDays +Repetitions }
    IReviewScheduler <|.. Sm2Scheduler
    IReviewScheduler <|.. LeitnerScheduler
    IReviewScheduler ..> SchedulingState
```

Schedulers are pure functions without a clock. Buttons send grades Again = 1, Hard = 3, Good = 4, Easy = 5.

**SM-2** (default), for grade `q`, ease factor `EF` (starts at 2.5), repetitions `n`, interval `I` in days:

```
q < 3  → n = 0, I = 1                                   (lapse)
q ≥ 3  → n = n + 1; I = 1 (n = 1), 6 (n = 2), round(I × EF) (n ≥ 3), EF from before this review
EF     = max(1.3, EF + 0.1 − (5 − q) × (0.08 + (5 − q) × 0.02))
due    = same time of day, I calendar days later
```

Because the interval uses the ease factor from before the review, Hard, Good and Easy give the same next interval; they differ in the new ease
factor and therefore in every later interval. Rounding is half-up; EF is kept to two decimals.

**Leitner**: five boxes with intervals 1, 3, 7, 14 and 30 days; a remembered card moves up one box, a forgotten card returns to box 1.

**Queue**: due cards (most overdue first, at most `Review:MaxDueCards`), then new cards up to `Review:NewCardsPerDay` per local day. Each queue
entry carries the interval each button would give. A card can be graded once per due day (a second grade answers 409); a `Version`
concurrency token on `ReviewState` stops parallel submissions. Each grade writes a `ReviewLog` row, the source of all statistics.

## Study materials: extraction in an isolated process

```mermaid
stateDiagram-v2
    [*] --> Uploaded : upload / paste (queued)
    Uploaded --> Extracting : worker starts
    Extracting --> Chunked : text extracted
    Extracting --> Uploaded : requeue (server stopped)
    Uploaded --> Failed : interrupted 3 times
    Extracting --> Failed : no text layer, damaged, too long, time limit
    Failed --> Uploaded : retry
    Chunked --> Generating : generation starts
    Generating --> Ready : generation done
    Generating --> Ready : failed / cancelled, has generated cards
    Generating --> Chunked : failed / cancelled, no generated cards
    Ready --> Generating : generate more
```

1. **Upload** (`DocumentService`): size ≤ 10 MB, counted while reading; format detected from the content (`%PDF-` signature, a Word package
   containing `word/document.xml` checked against ZIP bombs, text that decodes as UTF-8, UTF-16 or Windows-1251); extension must match.
   The original name is only a display name. Storage key `{owner}/{document}.{ext}` is generated by the server; `LocalFileStorage` refuses
   any key that would leave the upload folder and writes through a temporary file. Per-student storage is limited (500 MB by default).
2. **Queue**: the document id goes into an in-memory `Channel<T>`; the API answers 202 at once.
3. **Worker** (`DocumentProcessingWorker`): one document at a time, each in its own DI scope and with a time limit.
4. **Extraction**: `TextExtractorFactory` picks an `ITextExtractor` by type. For PDF and DOCX it is an `IsolatedTextExtractor`, which starts
   the API executable again with a reader argument (`DocumentReaderProcess`). The child process gets the file, a time limit, a memory limit
   (`DOTNET_GCHeapHardLimit`) and **none** of the server's environment variables, and returns the text on standard output. A crash, a stack
   overflow or a hang kills only the child: the document fails with "damaged or too complex". Plain text is read in the server.
   - PDF: PdfPig with layout analysis (reading order, headings by font size, page numbers dropped). Scanned PDFs without a text layer fail
     with a clear message.
   - DOCX: Open XML SDK (heading styles, lists, table rows as one paragraph).
   - Text and Markdown: Markdown or numbered headings.
5. **Normalisation** (`TextNormalizer`): Unicode NFC, invisible and control characters removed, ligatures split, hyphenated line breaks
   joined, Latin look-alike letters inside Cyrillic words repaired.
6. **Chunking** (`TextChunker`): each heading starts a section; paragraphs are grouped up to `Documents:MaxChunkTokens`; only an over-long
   paragraph is cut at sentence ends. Each chunk keeps its heading path (`Topic 3 › 3.1 Structure`).

## Card generation: local AI and rule-based fallback

```mermaid
classDiagram
    class ICardGenerator { <<interface>> +GenerateAsync(request) CardGenerationResult }
    class LlmCardGenerator { <<abstract>> template method: prompt → call model → parse → validate }
    class OllamaCardGenerator
    class ClaudeCardGenerator
    class RuleBasedCardGenerator
    class FallbackCardGenerator { decorator: AI first, rules on failure }
    ICardGenerator <|.. LlmCardGenerator
    LlmCardGenerator <|-- OllamaCardGenerator
    LlmCardGenerator <|-- ClaudeCardGenerator
    ICardGenerator <|.. RuleBasedCardGenerator
    ICardGenerator <|.. FallbackCardGenerator
    FallbackCardGenerator o-- ICardGenerator : AI generator
    FallbackCardGenerator o-- RuleBasedCardGenerator : fallback
```

`Ai:Provider` selects the composition at start: `Ollama` (default) → `FallbackCardGenerator(Ollama, rules)`; `RuleBased` → rules only;
`Claude` → `FallbackCardGenerator(Claude, rules)`, which also needs `Ai:Claude:Enabled=true` and `ANTHROPIC_API_KEY`. Claude is never chosen
automatically.

Job states:

```mermaid
stateDiagram-v2
    [*] --> Queued : POST /documents/{id}/generate
    Queued --> Running : worker picks it up
    Running --> Succeeded : all cards from the chosen generator
    Running --> FallbackUsed : rules replaced the AI (reason stored)
    Running --> Failed : no usable card at all
    Running --> Queued : server stopped (resume at next step)
    Queued --> Cancelled : student cancels
    Running --> Cancelled : student cancels (drafts kept)
```

```mermaid
sequenceDiagram
    autonumber
    participant S as Student
    participant API as GenerationService
    participant W as CardGenerationWorker
    participant G as FallbackCardGenerator
    participant O as Ollama
    S->>API: generate {count, kinds, generator, model}
    API->>API: quota, one active job, document text ready
    API-->>S: 202 job (Queued)
    API->>W: enqueue job id
    loop every step (≤ 5 cards of one kind from one passage)
        W->>G: generate(passage, kind, n)
        G->>O: /api/chat, JSON schema, think=false, num_ctx=8192
        O-->>G: JSON answer
        G->>G: parse, validate, ground in passage, deduplicate, shuffle options
        alt AI unavailable, too slow or answer unusable
            G->>G: RuleBasedCardGenerator, record reason
        end
        W->>W: save drafts + progress in one transaction
    end
    S->>API: poll GET /generation-jobs/{id}
```

- **Planning** (`GenerationPlan`, `PassageBuilder`): neighbouring chunks are merged into passages of about `Ai:PassageTokens`; the cards are
  spread evenly over the whole document and over the requested kinds; "generate more" starts with passages not used yet.
- **Prompt**: one card kind per request, at most `Ai:MaxCardsPerRequest` cards; the prompt length is checked against the context window
  before sending (Ollama would otherwise cut it silently). Lecture text is marked as data; chat control tokens are removed.
- **Untrusted output**: cards must be well formed, in the passage's language and grounded in it, without unknown links. Exact and near
  duplicates are removed, also across kinds and against existing cards. Multiple-choice options are deduplicated and shuffled in code.
- **Resume and cancel**: every step runs in its own scope and transaction, so a restart continues at `NextStep`; cancelling aborts the
  model request. A `Version` token settles a cancel that meets the worker.
- **Quota**: AI cards per student and UTC day (`Ai:DailyCardQuota`, per-account override by an administrator); one active job per student.
- **Isolation of failures**: a failed or cancelled generation never moves the document to `Failed`, so cards keep their source chunk.
- **Rules**: `RuleBasedCardGenerator` finds definitions ("X is a …", "X — це …", "… is called X") and writes basic and cloze cards; it cannot
  write multiple-choice questions.

## Quizzes and deterministic grading

```mermaid
stateDiagram-v2
    [*] --> InProgress : start (Created → InProgress in one request)
    InProgress --> Graded : submit (Submitted → Graded in one request)
    InProgress --> Abandoned : give up, or 24 h after the start
    Graded --> [*]
    Abandoned --> [*]
```

- `QuizBuilder` picks cards at random without repeats from New, Learning and Mature cards of an active deck; cards with a low ease factor or
  lapses weigh up to six times more. One open quiz per deck (partial unique index) and a `Version` token stop duplicates.
- Questions are **copies** (`QuizQuestion` → `TypedQuestion`, `ClozeQuestion`, `ChoiceQuestion`, created by `Card.CreateQuizQuestion`), so
  editing a card changes neither a running quiz nor an old result. Right answers leave the server only once the quiz is graded.
- Checkers (`IAnswerChecker`): `ChoiceAnswerChecker` for options; `ExactAnswerChecker` for short answers with digits or symbols;
  `FuzzyAnswerChecker` for words: at least 85 % similar overall, every word present in order, small typing mistakes allowed only in
  longer words, negations and a fixed list of meaning-changing prefixes and endings must match. No AI, no synonyms.
- Score = right answers / questions, rounded half up. Quizzes never change the review schedule.

## Groups and deck copies

```mermaid
flowchart LR
    owner([Group owner]) -->|creates, shares code| group[StudyGroup<br/>max 50 members]
    member([Member]) -->|joins with code| group
    member -->|shares own active deck| shared[SharedDeck]
    shared --> group
    member2([Other member]) -->|read-only view: accepted cards| shared
    member2 -->|"POST /decks/{id}/copy"| copy["Own copy<br/>all cards New"]
```

- A shared deck is shown read-only: accepted cards only; drafts, materials, lecture text, learning state and email addresses are never sent.
- Studying always happens on a **copy** (`Card.CopyTo`), because a card has one schedule. One copy per student and source deck; a copy is not
  updated from its source.
- Leaving or being removed ends the shares of that member in the group; removing a member also replaces the join code. Archiving the source
  hides it from the group; deleting it ends the share. Decks of blocked accounts are hidden until unblocked.
- Group changes raise a `Version`; a request that meets a concurrent change starts again on fresh data and checks permissions again.

## Statistics

`StatsService` answers from `ReviewLog`, card states and graded quizzes.

- The database counts reviews per 15-minute UTC slot; the service assigns slots to the student's local days (`StudyCalendar`). Every time
  zone offset is a multiple of 15 minutes, so local days are exact, also on days when clocks change.
- Figures: due today and this week, streak, retention (grades ≥ 3), study time, mastery (interval ≥ 21 days), quiz accuracy, reviews per day,
  card states, weakest topics (sections and tags with an average grade below 4) and per-deck figures.
- **Deleting keeps numbers**: deleting a card or deck removes its content everywhere but keeps review logs and quiz scores without text.

## Import and export

```mermaid
classDiagram
    class IDeckExporter { <<interface>> +Format +Export(deck, cards) }
    class IDeckImporter { <<interface>> +Format +Read(stream) }
    IDeckExporter <|.. JsonDeckExporter
    IDeckExporter <|.. CsvDeckExporter
    IDeckImporter <|.. JsonDeckImporter
    IDeckImporter <|.. CsvDeckImporter
    ImportExportService --> IDeckExporter
    ImportExportService --> IDeckImporter
```

- Export includes cards (basic, cloze, multiple choice, explanation, status Draft/Suspended, provenance) and, in JSON, deck title, subject and
  tags. No ids, names, emails, progress or materials.
- Import is two-step: `dryRun=true` checks the file and lists problems; a real import saves all valid cards in one transaction. Duplicates
  (same kind, front and back, ignoring case and spacing) are skipped. Limits: 5 MB and 2000 cards.
- CSV is written as UTF-8 with BOM and commas; reading also accepts semicolons, tabs, UTF-16 and Windows-1251. `CsvFormulaGuard` prefixes
  `=`, `+`, `-`, `@` with an apostrophe wherever a cell could begin, and removes it again on import.

## Administration and audit log

- Administrators exist only through configuration (`SeedAdmin:*` at start); there is no role change in the app, so nobody can escalate and
  the last administrator cannot be lost (nobody blocks themselves; the caller must still be an active administrator inside the same
  exclusive transaction).
- `AdminService`: account list with search and filters (paged), block/unblock, per-account AI limit, AI provider status and models, usage.
- Blocking changes the session stamp (all sessions end), cancels waiting and running generations and hides the student's shared decks.
- **Audit log** (`AuditEntry`, `IAuditLog`): registration, sign-in (also failed ones of existing accounts), card generation, deletion of decks,
  materials and groups, every administrative change, and refused attempts by non-administrators (the same refusal at most once a minute).
  Entries are written in the same transaction as the change, hold ids instead of text, cannot be changed through the app and expire after
  `Audit:RetentionDays`.

## Background workers, recovery and the database

| Hosted service | Work | Recovery |
|---|---|---|
| `DocumentProcessingWorker` | Extracts and chunks one material at a time | At start re-queues `Uploaded` and `Extracting` documents; an idle sweep finds work known only to the database; after 3 interrupted attempts a document fails |
| `CardGenerationWorker` | Runs one generation job at a time, step by step | At start re-queues `Queued`/`Running` jobs and documents left `Generating`; continues at `NextStep`; at most `Ai:MaxAttempts` interruptions without progress |
| `DatabaseCleanupWorker` | Once a day deletes expired audit entries and long-expired refresh tokens | Runs again at the next start |

**Database start-up** (`DatabaseInitializer`, `MigrationGuard`):

```mermaid
flowchart TD
    start([API start]) --> lock{"studyforge.db.lock free?"}
    lock -- no --> refuse[Stop: another server is starting with this database]
    lock -- yes --> marker{"Marker of an interrupted<br/>update found?"}
    marker -- yes --> restore[Put back the copy named in the marker]
    marker -- no --> efl[Remove an abandoned EF Core migration lock]
    restore --> efl
    efl --> newer{"Database has a migration<br/>this program does not know?"}
    newer -- yes --> refuse2[Stop: database is newer than the program]
    newer -- no --> pending{"Existing database<br/>with pending migrations?"}
    pending -- "no (new or up to date)" --> wal
    pending -- yes --> copy["Copy to studyforge-backup-time-version.db,<br/>write marker"]
    copy --> migrate[Apply migrations, check foreign keys]
    migrate -- success --> done[Remove marker] --> wal
    migrate -- failure --> back[Put the copy back, stop with a message]
    wal[Switch on WAL journal] --> ready([Serve requests])
```

SQLite runs in WAL mode, so a consistent backup needs `studyforge.db` together with its `-wal` and `-shm` files while the server is
stopped. Only one server may use a database at a time.

## Security boundaries and data isolation

| Boundary | Enforcement |
|---|---|
| Browser ↔ API | JWT bearer token on every request except the five sign-in endpoints and the health check; refresh token only in an HttpOnly, SameSite=Strict cookie limited to `/api/auth` |
| Student ↔ student | Every query of decks, cards, materials, jobs, quizzes and statistics filters by the current user; somebody else's id answers **404** (not 403), so ids reveal nothing. Tested for all 70 operations |
| Student ↔ group | Only members see a group; shared decks expose accepted card content only |
| Student ↔ administrator | Administrators see accounts and usage but never decks, cards or materials of others; `/api/admin/*` requires the `Admin` role |
| API ↔ uploaded files | Server-generated storage keys, path traversal refused, content-based format detection, size and storage limits; files are encrypted (AES-256-GCM) and checked before they are read |
| API ↔ hostile documents | PDF/DOCX parsed in a child process with time and memory limits and an empty environment |
| API ↔ AI model | Ollama only at a loopback address, only approved local models (cloud model names refused), prompt and answer treated as untrusted |
| API ↔ paid cloud | Claude needs provider setting, explicit switch and a key in the environment; never a fallback |
| Errors | One exception handler; RFC 7807 problem documents; unexpected errors are logged on the server and answered without details |
| Logs and audit | No passwords, tokens, lecture text, card text or file names |

## Data model

```mermaid
erDiagram
    USER ||--o{ REFRESH_TOKEN : has
    USER ||--o| TWO_FACTOR_AUTH : "may have"
    USER ||--o{ DECK : owns
    DECK ||--o{ CARD : contains
    DECK ||--o{ DOCUMENT : has
    DOCUMENT ||--o{ CHUNK : "split into"
    CHUNK |o--o{ CARD : "source of"
    DOCUMENT |o--o{ GENERATION_JOB : "generated by"
    USER ||--o{ GENERATION_JOB : starts
    CARD ||--o| REVIEW_STATE : "scheduled by"
    CARD |o--o{ REVIEW_LOG : "reviewed in"
    USER ||--o{ REVIEW_LOG : writes
    DECK |o--o{ QUIZ : "quizzed in"
    QUIZ ||--o{ QUIZ_QUESTION : contains
    CARD |o--o{ QUIZ_QUESTION : "copied into"
    USER ||--o{ STUDY_GROUP : owns
    STUDY_GROUP ||--o{ GROUP_MEMBER : has
    USER ||--o{ GROUP_MEMBER : "is"
    STUDY_GROUP ||--o{ SHARED_DECK : has
    DECK ||--o{ SHARED_DECK : "shared as"
    AUDIT_ENTRY }o..o| USER : "actor (id only)"
```

`|o` marks a reference that becomes empty when its target is deleted (history is kept). `AuditEntry` has no foreign keys.
