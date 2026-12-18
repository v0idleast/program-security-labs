# StudyForge — Programmer manual

For developers who change or extend StudyForge: source layout, design, development environment, build and test, conventions, database
migrations, extension points, error handling, security and the contribution workflow. Read it together with the
[architecture description](../architecture.md), which has the diagrams, and the [API guide](../api.md).

## Contents

1. [Overview](#1-overview)
2. [Source layout](#2-source-layout)
3. [Domain model and design patterns](#3-domain-model-and-design-patterns)
4. [Development environment](#4-development-environment)
5. [Build, run and test](#5-build-run-and-test)
6. [Coding conventions](#6-coding-conventions)
7. [Database and migrations](#7-database-and-migrations)
8. [Error handling](#8-error-handling)
9. [Authentication and authorisation](#9-authentication-and-authorisation)
10. [Extending StudyForge](#10-extending-studyforge)
11. [Frontend development](#11-frontend-development)
12. [CI and contribution workflow](#12-ci-and-contribution-workflow)

## 1. Overview

| Part | Technology | Entry point |
|---|---|---|
| Backend | C# / .NET 10, ASP.NET Core controllers, EF Core 10 + SQLite, ASP.NET Core Identity, JWT | `backend/src/StudyForge.Api/Program.cs` |
| Frontend | React 19, TypeScript 7 strict, Vite 8, React Router, TanStack Query 5, Tailwind CSS 4, Recharts | `frontend/src/main.tsx`, `frontend/src/router.tsx` |
| AI | Ollama HTTP API (`/api/chat`) through a typed `HttpClient`; optional official Anthropic SDK | `backend/src/StudyForge.Infrastructure/Generation` |
| Tests | xUnit 2, FluentAssertions 7, `WebApplicationFactory`; Vitest 5, Testing Library, jsdom | `backend/tests/*`, `frontend/src/**/*.test.ts(x)` |

The backend is a clean architecture: `Api` → `Application` → `Domain`, with `Infrastructure` implementing the application's ports. The
domain has no package references.

## 2. Source layout

```
backend/
├── StudyForge.sln
├── Directory.Build.props          net10.0, nullable, implicit usings; warnings as errors + XML docs for Domain and Application
├── Directory.Packages.props       every NuGet version (central package management)
├── global.json                    SDK 10.0.100, roll forward within 10.0
├── .config/dotnet-tools.json      local dotnet-ef
├── src/
│   ├── StudyForge.Domain/         Cards, Decks, Documents, Generation, Quizzes, Reviews, Groups, Statistics, Auditing, Users, Exceptions, Common
│   ├── StudyForge.Application/    one folder per use case area: services, ports (interfaces), request/response records, settings
│   ├── StudyForge.Infrastructure/ Persistence (DbContext, Configurations, Migrations, Repositories), Identity, Documents,
│   │                              Generation (Ollama, Claude, rules, worker), Storage, Demo, Time
│   └── StudyForge.Api/            Controllers, Auth, ErrorHandling, OpenApi, Configuration, Filters, Health, appsettings*.json
└── tests/
    ├── StudyForge.Domain.Tests/          pure unit tests of rules and algorithms
    ├── StudyForge.Application.Tests/     services with fakes (no database, no network)
    ├── StudyForge.Infrastructure.Tests/  extractors on samples/, storage, Ollama client with a stub handler, migrations
    └── StudyForge.Api.IntegrationTests/  the real API in memory, in-memory SQLite, every route's access rules

frontend/src/
├── api/          one module per resource; client.ts (fetch wrapper, token, refresh, problem parsing)
├── components/   UI by feature: cards, documents, generation, review, quiz, stats, groups, transfer, admin, decks, forms
├── hooks/        useAuth, useTheme, usePaged, useFilters, useQuizAutosave, useCopyDeck, …
├── lib/          pure logic with tests: validation, cloze, review, quiz, stats, transfer, groups, time zone, ui helpers
├── pages/        one per route (+ pages/admin)
├── test/         test setup and helpers
├── router.tsx    route table, RequireAuth / admin guard, page titles
└── main.tsx

samples/          lecture files in English and Ukrainian, a scanned PDF and invalid files; test fixtures
scripts/          run-dev.sh, run-demo.sh
docs/             manuals, architecture, API guide, configuration, troubleshooting, screenshots
```

Namespaces follow folders (`StudyForge.Application.Generation`). One public type per file, file name = type name.

## 3. Domain model and design patterns

Entities derive from `Entity` (id) or `AuditableEntity` (adds `CreatedAt`/`UpdatedAt`). Their state changes only through methods that check
the current state and throw `InvalidStateTransitionException` otherwise — for example `card.Accept(now)`, `document.StartExtraction(now)`,
`job.Cancel(now)`, `quiz.Submit(...)`.

| Pattern | Where | Purpose |
|---|---|---|
| Inheritance + template method | `Card` → `BasicCard`, `ClozeCard`, `MultipleChoiceCard` (`Front`, `Back`, `CreateQuizQuestion`, `CopyContent`) | Card kinds in one table (TPH, discriminator `Kind`) |
| Inheritance + template method | `QuizQuestion` → `TypedQuestion`, `ClozeQuestion`, `ChoiceQuestion` (`Grade`) | Quiz questions as copies of cards |
| Strategy | `IReviewScheduler` → `Sm2Scheduler`, `LeitnerScheduler` | Exchangeable scheduling |
| Strategy | `IAnswerChecker` → `ExactAnswerChecker`, `FuzzyAnswerChecker`, `ChoiceAnswerChecker` | Deterministic grading |
| Strategy + factory | `ITextExtractor` → `PdfTextExtractor`, `DocxTextExtractor`, `PlainTextExtractor`; `TextExtractorFactory` | One reader per format |
| Decorator / isolation | `IsolatedTextExtractor` wraps PDF/DOCX extraction in a child process | Hostile files cannot crash the server |
| Strategy + template method + decorator | `ICardGenerator` → `LlmCardGenerator` (abstract) → `OllamaCardGenerator`, `ClaudeCardGenerator`; `RuleBasedCardGenerator`; `FallbackCardGenerator` | Exchangeable AI providers with a rule-based fallback |
| Strategy | `IDeckExporter` / `IDeckImporter` → JSON and CSV implementations | File formats |
| Ports and adapters | `IFileStorage`, `IClock`, `ICurrentUser`, `IAuditLog`, queues, repositories (`IRepository<T>` and specific ones) | Application independent of infrastructure |
| Aggregate | `StudyGroup` owns `GroupMember` and `SharedDeck` | Group invariants (50 members, roles) in one place |
| Producer/consumer | `Channel<T>` queues + `BackgroundService` workers | Background extraction and generation |
| Optimistic concurrency | `Version` tokens on `ReviewState`, `GenerationJob`, `Quiz`, `StudyGroup` | Parallel requests settle without locks |
| Value objects | `ReviewGrade`, `SchedulingState`, `ClozeText`, `TokenBudget`, `Passage`, `StudyCalendar`, `Percentage` | Small, validated, immutable |
| Polymorphic JSON | `CardContent` with `[JsonDerivedType]` per kind | Typed request bodies |
| Paged query | `PageQuery` → `UserQuery`, `AuditQuery`; `PagedResult<T>` | Administration lists |

Domain exceptions: `DomainException` → `InvalidStateTransitionException`, `DomainValidationException` (has a field name),
`DomainConflictException`, `QuotaExceededException`; application exceptions: `EntityNotFoundException`, `AccessDeniedException`,
`ConflictException`, `RequestValidationException`, `AuthenticationFailedException`.

## 4. Development environment

- .NET SDK 10.0.100+, Node.js 24+, Git, bash; optionally Ollama for manual AI tests (never needed for automated tests).
- Any editor; the repository has no editor-specific files. Rider, Visual Studio or VS Code with the C# Dev Kit open `backend/StudyForge.sln`.
- First time:

  ```bash
  (cd backend && dotnet restore && dotnet tool restore)
  (cd frontend && npm ci)
  ```

- Development data: `./scripts/run-dev.sh` uses `backend/src/StudyForge.Api/studyforge.db`; `./scripts/run-demo.sh` uses its own database
  in `demo-data/` with ready-made accounts. To experiment safely, point `ConnectionStrings__Default` and `Storage__RootPath` at a scratch folder.
- Swagger UI at http://localhost:5080/swagger in Development.

## 5. Build, run and test

```bash
# backend
cd backend
dotnet build                      # warning-free; Domain and Application treat warnings as errors
dotnet test                       # all four test projects
dotnet test tests/StudyForge.Domain.Tests --filter "FullyQualifiedName~Sm2"   # a subset

# frontend
cd frontend
npm run lint                      # oxlint --deny-warnings
npm test                          # vitest run
npm run build                     # tsc -b && vite build
npm run test:watch                # while developing
```

| Test project | Tests | What |
|---|---|---|
| `StudyForge.Domain.Tests` | 524 | SM-2 values, Leitner, every state transition (valid and invalid), chunker, normaliser, cloze parser, answer checkers, quiz builder, rule-based finder |
| `StudyForge.Application.Tests` | 361 | Services with in-memory fakes: ownership, quotas, generation steps, fallback reasons, import rules, statistics |
| `StudyForge.Infrastructure.Tests` | 107 | Extractors on `samples/`, encryption and backups, hostile files, storage traversal, Ollama client against a stub `HttpMessageHandler`, migrations from every version, migration recovery |
| `StudyForge.Api.IntegrationTests` | 297 | HTTP flows, problem details, every route without sign-in, as another student and as a non-admin, OpenAPI document |
| Frontend (Vitest) | 263 | `lib/` logic, components, pages with mocked API modules |

Rules: every domain rule gets a unit test; tests never call Ollama or Claude (use a fake `ICardGenerator` or a stub HTTP handler); integration
tests use `StudyForgeApiFactory`, which gives each test class a private in-memory database and upload folder. Domain line coverage is above
80 %:

```bash
cd backend && dotnet test tests/StudyForge.Domain.Tests --collect:"XPlat Code Coverage"
```

## 6. Coding conventions

**C#**

- File-scoped namespaces; nullable reference types; `var` where the type is obvious.
- PascalCase for types and members, `_camelCase` for private fields, `I` prefix for interfaces, `Async` suffix on asynchronous methods;
  pass `CancellationToken` through every asynchronous call.
- Entities: private setters, invariants in constructors and methods, no public mutable collections.
- Controllers are thin: bind and validate → call one application service → return a DTO. No EF Core queries in controllers; never return
  entities, always `record` DTOs.
- Time comes from `IClock`, never `DateTime.Now`; store UTC; local days only through `StudyCalendar`.
- Prefer a strategy or a polymorphic method over a `switch` on a type where an interface exists.
- XML documentation on every public type and member of Domain and Application (enforced by the build); it also feeds Swagger.
- Settings classes with a `SectionName` and validation at start (`ValidateOnStart`).
- No secrets in code or settings files.

**TypeScript / React**

- Strict TypeScript, no `any`; function components and hooks.
- Server state only through TanStack Query; HTTP only through `src/api/*`.
- Pages in `src/pages`, reusable UI in `src/components`, logic that can be tested without React in `src/lib`.
- Tailwind classes; every view must work in light and dark theme and at 375 px width; keyboard and screen-reader accessible (labels,
  focus management, `aria-*`).

**Text in the UI** is English and plain; errors say what to do next. AI output is always labelled with its provider and model, rule-based
output is never called AI.

## 7. Database and migrations

- `StudyForgeDbContext` with one `IEntityTypeConfiguration<T>` per entity in `Persistence/Configurations`.
- Collections such as tags and options are JSON columns; `DateTimeOffset` values that are filtered or sorted are stored as sortable
  integers (`DateTimeOffsetToBinaryConverter`) because SQLite cannot compare `DateTimeOffset`.
- Concurrency: `Version` tokens; repositories turn `DbUpdateConcurrencyException` and unique-index violations into `ConflictException` (409).

Add a migration after changing the model (the EF Core CLI opens the configured database, so point it at a scratch file):

```bash
cd backend
dotnet tool restore
ConnectionStrings__Default="Data Source=/tmp/studyforge-ef.db" dotnet ef migrations add <Name> \
  --project src/StudyForge.Infrastructure --startup-project src/StudyForge.Api --output-dir Persistence/Migrations
```

Then:

1. Read the generated migration. SQLite rebuilds a table for many changes; make sure data is copied, not lost.
2. Add or extend the migration tests in `StudyForge.Infrastructure.Tests` (databases of every earlier version are migrated and compared).
3. Start the API on a copy of a real database: `DatabaseInitializer` copies it, migrates it and restores it on failure.

Never edit a migration that has been released; add a new one.

## 8. Error handling

One `IExceptionHandler` (`Api/ErrorHandling/GlobalExceptionHandler.cs`) turns exceptions into RFC 7807 problem documents:

| Exception | Status |
|---|---|
| `RequestValidationException`, `DomainValidationException` | 400 validation problem (`errors` keyed by field) |
| `AuthenticationFailedException` | 401 |
| `AccessDeniedException` | 403 |
| `EntityNotFoundException` | 404 |
| `ConflictException`, `DomainConflictException`, `InvalidStateTransitionException` | 409 |
| other `DomainException` | 400 |
| `BadHttpRequestException` (e.g. body too large) | its status (413 …) |
| anything else | 500, logged with the trace id, no details in the answer |

Model validation by data annotations on request records also produces 400 validation problems. Unknown routes and status codes without a
body get a problem document through `UseStatusCodePages`. In application code, throw the matching exception with a message that is safe
to show to the student; never return error codes by hand from controllers. Document every possible status on the action with
`<response code="…">` and `[ProducesResponseType]`.

## 9. Authentication and authorisation

- `AuthService` (Application) handles registration, sign-in, refresh-token rotation and sign-out; `JwtAccessTokenIssuer` (Api) signs access
  tokens with claims for user id, role and session stamp.
- `MapControllers().RequireAuthorization()`: every action needs a signed-in user. Opt out only with `[AllowAnonymous]` (the five sign-in
  endpoints).
- On every authenticated request `AuthService.IsSessionValidAsync` compares the token's session stamp and role with the account; a blocked
  account or a changed stamp gives 401.
- Second factor: `AccountSecurityService` changes it, `SecondFactorVerifier` checks codes, `SessionIssuer` starts sessions. See
  [access control](../security/ACCESS_CONTROL.md).
- Roles: `[Authorize(Roles = UserRoles.Admin)]` on `AdminController`. `AuditingAuthorizationResultHandler` records refused administrative
  calls in the audit log.
- **Ownership is enforced in the application layer**: services read `ICurrentUser.UserId` and query only the caller's rows; a foreign id
  throws `EntityNotFoundException` (404). A new endpoint must follow this rule — `Security/EveryEndpointTests` calls every route without a
  token, as a student on administration, and as another student with real ids, and fails for an unprotected route.
- Rate limiting policies `credentials` and `join-group` (`[EnableRateLimiting]`).

## 10. Extending StudyForge

### 10.1 A new card kind

1. Domain: add a value to `CardKind`; create `XyzCard : Card` with its content, validation, `Front`, `Back`, `CreateQuizQuestion`
   (possibly a new `QuizQuestion` subclass with its `Grade`) and `CopyContent`.
2. Infrastructure: an `XyzCardConfiguration` for its columns; add a migration.
3. Application: `XyzCardContent : CardContent` with `[JsonDerivedType]`, mapping in `CardDto`; generation (prompt schema in
   `CardPromptBuilder`, parsing in `CardAnswerParser`) if AI should write it; import/export mapping (`CardRecord`, `CsvColumns`,
   `JsonDeckFormat`).
4. Frontend: types in `src/api/cards.ts`, editor (`components/cards/CardForm.tsx`), display (`CardFaces.tsx`), quiz view.
5. Tests for each step, including invalid content and a round trip through export and import.

### 10.2 A new document format

1. Add a value to `DocumentFileType` and detection by **content** in `DocumentFormatDetector` (never by extension alone).
2. Implement `ITextExtractor` (`FileType`, `ExtractAsync(Stream, CancellationToken)` returning `ExtractedText` with blocks and headings).
3. Register it in `Infrastructure/DependencyInjection.cs`. If the parsing library could crash, recurse deeply or allocate without limit,
   register it through `IsolatedTextExtractor` and teach `DocumentReaderProcess` to run it.
4. Add sample files (valid, damaged, hostile) to `samples/` and extractor tests in `StudyForge.Infrastructure.Tests`.
5. Frontend: accepted types in `lib/documents.ts` and the upload hint.

### 10.3 A new review scheduler

1. Implement `IReviewScheduler.Schedule(SchedulingState, ReviewGrade)` as a pure function in the domain; add a value to
   `ReviewSchedulerKind`.
2. Choose it in the factory in `Program.cs` (`builder.Services.AddSingleton<IReviewScheduler>(…)`).
3. Unit-test it with a table of known values, lapses and limits (`SchedulingState.MaxIntervalDays`).

### 10.4 A new AI provider

1. Add a value to `AiProvider` (configuration) and `GenerationProvider` (stored on jobs and cards).
2. Derive from `LlmCardGenerator`: `Provider`, `Budget`, `PrepareAsync` (check availability, pick the model) and `SendAsync` (one request,
   JSON answer, honour cancellation). Parsing, validation, grounding and deduplication are inherited.
3. Implement `IAiModelCatalog` (models and availability; must not throw for an unreachable service).
4. Register both in `AddCardGeneration` and wrap the generator in `FallbackCardGenerator` with the rules.
5. Keep the AI rules: no paid service by default or as a fallback; secrets only from the environment; treat lecture text in prompts as
   data and the answer as untrusted; record a fallback reason; never let a failed generation move the document to `Failed`.
6. Test with a stub `HttpMessageHandler` (success, broken JSON, cut-off answer, timeout, not running, model missing). Never call a real
   service from tests or CI.

### 10.5 A new endpoint

Add the use case to an application service (ownership check, validation, audit entry if it is an administrative or destructive action),
a thin controller action with XML comments, `<response>` codes and `[ProducesResponseType]`, a DTO record, an integration test, and the
frontend function in `src/api`. `OpenApiDocumentTests` checks that the operation has a summary and states who may call it.

## 11. Frontend development

- `npm run dev` serves the app at http://localhost:5173 and forwards `/api` to `STUDYFORGE_API_URL` (default `http://localhost:5080`).
- `src/api/client.ts` adds the access token, refreshes it once on 401, and turns problem documents into `ApiError` with field errors.
- Queries are keyed per resource (`cardKeys`, `quizKeys`, …); mutations invalidate the keys they change.
- Polling uses `refetchInterval` only while something is pending.
- Tests: `src/lib/*.test.ts` for logic; component and page tests with Testing Library and mocked `src/api` modules.

## 12. CI and contribution workflow

**CI** (`.github/workflows/ci.yml`, GitHub Actions on Ubuntu) runs on every push to `main` and on pull requests: backend restore, Release
build and tests; frontend `npm ci`, lint, tests and build. It needs no secrets, model files or network services.

**Workflow**

1. Create a branch from `main`.
2. Make a small, focused change with tests; keep the build warning-free.
3. Run locally: `dotnet build && dotnet test` in `backend`, `npm run lint && npm test && npm run build` in `frontend`.
4. Update the documentation that describes the changed behaviour (README, manuals, configuration reference).
5. Commit with a [Conventional Commits](https://www.conventionalcommits.org/) message in the imperative mood: `feat(cards): add image
   occlusion card`, `fix(api): return 404 for a foreign deck`, `docs: describe the backup procedure`. Types: feat, fix, refactor, test, docs,
   chore, build, ci, style, perf. Explain *why* in the body when it is not obvious.
6. Open a pull request; CI must be green before merging.

Never commit secrets, databases (`*.db*`), `uploads/`, `demo-data/`, `node_modules/`, `bin/`, `obj/` or `dist/` (all in `.gitignore`).
Package versions change only in `backend/Directory.Packages.props` and `frontend/package.json`; FluentAssertions stays on 7.x (the last
Apache-2.0 release).
