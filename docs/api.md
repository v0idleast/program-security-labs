# API guide

StudyForge has a REST API under `/api`, used by the web app and usable from any HTTP client. The complete, always-current reference is the
OpenAPI document that the server generates from the code:

| What | Where (Development environment) |
|---|---|
| Swagger UI | http://localhost:5080/swagger |
| OpenAPI 3 document | http://localhost:5080/swagger/v1/swagger.json |

Swagger is switched on only when `ASPNETCORE_ENVIRONMENT=Development` (what `scripts/run-dev.sh` uses). Every operation there lists who may
call it, its parameters, request and response models with field descriptions, and its error answers. This guide explains the conventions
and gives an overview.

## Contents

- [Conventions](#conventions)
- [Authentication](#authentication)
- [Errors](#errors)
- [Walkthrough with curl](#walkthrough-with-curl)
- [Endpoints](#endpoints)
- [Limits](#limits)

## Conventions

- **JSON** with camelCase names; enums travel as names (`"Draft"`, `"MultipleChoice"`). Times are ISO 8601 in UTC.
- **Ids** are GUIDs.
- **Ownership**: decks, cards, materials, generation jobs and quizzes belong to one student. Somebody else's id answers **404**, exactly as
  an id that does not exist.
- **Time zones**: endpoints that count days accept `timeZone`, an IANA name such as `Europe/Kyiv` (default `UTC`). The web app sends the
  browser's zone. Days of the AI limit, the group leaderboard and administration are always UTC.
- **Long work** (processing a material, generating cards) answers **202 Accepted** with the resource; poll it until its status is final.
- **Paging**: the administration lists take `page` (from 1) and `pageSize` (1–100, default 20) and return `{ items, total, page, pageSize }`.
  Other lists are complete (the quiz history returns the newest 50).
- **Polymorphic card content**: card requests carry `content` with a `kind` discriminator:
  `{"kind":"Basic","question":"…","answer":"…"}`, `{"kind":"Cloze","text":"The {{c1::nucleus}} holds the {{c2::DNA}}."}`,
  `{"kind":"MultipleChoice","question":"…","options":["A","B","C"],"correctIndex":1}`.

## Authentication

| Step | Request | Result |
|---|---|---|
| Register | `POST /api/auth/register` `{email, password, displayName}` | 201, signed in as Student |
| Sign in | `POST /api/auth/login` `{email, password}` | 200 `{user, accessToken, accessTokenExpiresAt}` and cookie `sf_refresh` |
| … with a second factor | the same request | **202** `{challengeToken, expiresAt}` and no cookie |
| Second step | `POST /api/auth/login/two-factor` `{challengeToken, code}` within 5 minutes | 200 as above; `code` is from the app or a recovery code |
| Call the API | header `Authorization: Bearer <accessToken>` | |
| Renew | `POST /api/auth/refresh` with the cookie | New access token and new cookie (the old one is revoked) |
| Sign out | `POST /api/auth/logout` | 204; the cookie's token is revoked |
| Who am I | `GET /api/auth/me` | The current user |

- Password: 8–128 characters with at least one letter and one digit; frequent passwords are refused. Display name: 2–50 characters.
- The access token is valid for 15 minutes, the refresh token for 7 days (configurable). The refresh cookie is `HttpOnly`, `SameSite=Strict`,
  limited to the path `/api/auth`, and `Secure` when the request came over HTTPS.
- Presenting an already-used refresh token revokes all sessions of the account (it was copied), except within 30 s of its rotation.
- Five wrong passwords or codes lock an account for 15 minutes. Login and registration allow 10 requests per IP address and minute (429 beyond).
- A blocked account gets 403 at sign-in, and 401 on every other request at once.
- Administration (`/api/admin/*`) requires the role `Admin` and, unless `TwoFactor:RequiredForAdmins` is off, a session with a second factor; others get 403.

## Errors

Every error is an [RFC 7807](https://www.rfc-editor.org/rfc/rfc7807) problem document with content type `application/problem+json`:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Invalid state transition",
  "status": 409,
  "detail": "Card in state 'New' cannot perform 'Accept'.",
  "traceId": "00-…"
}
```

Validation errors (400) add `errors`, keyed by the field name:

```json
{ "title": "One or more validation errors occurred.", "status": 400,
  "errors": { "Password": ["Password must contain at least one letter and one digit."] } }
```

| Status | Meaning in StudyForge |
|---|---|
| 400 | Invalid input; see `errors`. Also an unknown time zone or a period outside 1–365 days |
| 401 | Not signed in, token expired or revoked, account blocked; wrong email or password at sign-in |
| 403 | Signed in but not allowed: blocked account at sign-in, administration without the role, a group action reserved for the owner |
| 404 | Does not exist, or belongs to somebody else |
| 409 | Valid but not possible now: archived deck, wrong card or quiz state, card not due, a generation already running, a duplicate, a change made by another request at the same moment |
| 413 | File larger than the limit |
| 429 | Too many sign-in, registration or group-join attempts in a minute |
| 500 | Unexpected error; details are only in the server log |

## Walkthrough with curl

With the API running (`./scripts/run-dev.sh`) in a POSIX shell:

```bash
API=http://localhost:5080/api
# Register (or use /auth/login for an existing account) and keep the refresh cookie in a file
TOKEN=$(curl -s -c cookies.txt -H 'Content-Type: application/json' \
  -d '{"email":"reader@example.test","password":"reading-42","displayName":"Reader"}' \
  $API/auth/register | sed -E 's/.*"accessToken":"([^"]+)".*/\1/')

# Create a deck and a card
DECK=$(curl -s -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"title":"Networks","subject":"CS","tags":["exam"]}' $API/decks | sed -E 's/^\{"id":"([^"]+)".*/\1/')
curl -s -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d "{\"deckId\":\"$DECK\",\"content\":{\"kind\":\"Basic\",\"question\":\"Port of HTTPS?\",\"answer\":\"443\"}}" $API/cards

# Today's review queue and the deck as CSV
curl -s -H "Authorization: Bearer $TOKEN" "$API/reviews/due?timeZone=Europe/Kyiv"
curl -s -H "Authorization: Bearer $TOKEN" -o networks.csv "$API/decks/$DECK/export?format=csv"

# A new access token from the refresh cookie
curl -s -b cookies.txt -c cookies.txt -X POST $API/auth/refresh
```

`jq` makes the extraction of ids simpler if it is installed. Delete `cookies.txt` afterwards: it holds a live session.

## Endpoints

78 operations in 12 groups. "Owner" means the signed-in student who owns the resource.

### Health

| Endpoint | Purpose |
|---|---|
| `GET /api/health` | `{status, version, checks:{database}}`; anonymous; 503 when the database is not reachable |

### Account security

Wrong passwords and codes are answered with 400 and the field, because the session itself is fine. Every change ends all other sessions and returns
a new one.

| Endpoint | Purpose |
|---|---|
| `POST /api/auth/password` `{currentPassword, newPassword}` | Change the password |
| `GET /api/auth/two-factor` | `{isEnabled, enabledAt, recoveryCodesLeft, isRequired}` |
| `POST /api/auth/two-factor/setup` `{password}` | Key for the app as text and `otpauth://` address; changes nothing yet |
| `POST /api/auth/two-factor/enable` `{code}` | Turn it on → new session and ten recovery codes (shown once) |
| `POST /api/auth/two-factor/disable` `{password, code}` | Turn it off; 409 for administrators |
| `POST /api/auth/two-factor/recovery-codes` `{password, code}` | Replace the recovery codes |

### Decks and cards

| Endpoint | Purpose |
|---|---|
| `GET /api/decks?archived=` · `POST /api/decks` | Own active (or archived) decks with card counts · create |
| `GET` · `PUT` · `DELETE /api/decks/{id}` | Read · change title, subject, tags · delete with cards, materials and files |
| `POST /api/decks/{id}/archive` · `/unarchive` | Archive (read-only) · restore |
| `GET /api/decks/{id}/cards?status=` | Cards of a deck, optionally one status |
| `POST /api/cards` · `GET` · `PUT` · `DELETE /api/cards/{id}` | Hand-written card (starts `New`) · read · edit · delete |
| `POST /api/cards/{id}/accept` · `/reject` · `/suspend` · `/unsuspend` | Lifecycle transitions; 409 when not allowed |
| `POST /api/cards/bulk-accept` `{deckId, cardIds?}` | Accept the given drafts, or all drafts of the deck |
| `GET /api/cards/{id}/source` | The section of lecture text a generated card came from |

### Reviews

| Endpoint | Purpose |
|---|---|
| `GET /api/reviews/due?deckId=&timeZone=` | Due cards (most overdue first, at most 200), then new cards within the daily limit; each with the interval every grade would give |
| `POST /api/reviews` `{cardId, grade, elapsedMs, timeZone}` | Grade 0–5 (the app sends 1, 3, 4, 5); returns the new interval, ease factor and due time; 409 if the card is not due |

### Study materials and generation

| Endpoint | Purpose |
|---|---|
| `POST /api/decks/{id}/documents` (multipart, field `file`) | Upload PDF, DOCX, TXT or Markdown → 202 |
| `POST /api/decks/{id}/documents/text` `{title, text}` | Pasted text, 20–200 000 characters → 202 |
| `GET /api/decks/{id}/documents` · `GET /api/documents/{id}` | Materials of a deck · one material with status (poll it) |
| `GET /api/documents/{id}/chunks` | Extracted text, section by section |
| `POST /api/documents/{id}/retry` · `DELETE /api/documents/{id}` | Process a failed material again · delete it (409 while processing) |
| `POST /api/documents/{id}/generate` `{count, kinds, generator, model?}` | Start a job: `generator` is `Auto` (AI, rules as fallback) or `RuleBased` → 202 |
| `GET /api/generation-jobs/{id}` · `POST /api/generation-jobs/{id}/cancel` | Progress (poll it) · cancel, keeping drafts made so far |
| `GET /api/decks/{id}/generation-jobs` | Newest job of every material of a deck |
| `GET /api/ai/status` | Whether AI works now, approved and installed models, AI cards left today |

Material states: `Uploaded` → `Extracting` → `Chunked` → (`Generating` → `Ready`), or `Failed` with a message. Job states: `Queued` →
`Running` → `Succeeded`, `FallbackUsed` (with `fallbackReason`), `Failed` or `Cancelled`.

### Quizzes

| Endpoint | Purpose |
|---|---|
| `POST /api/decks/{id}/quizzes` `{count, kinds?}` | Start a quiz of 1–50 questions (fewer if the deck has fewer suitable cards); one open quiz per deck |
| `GET /api/decks/{id}/quizzes` | Quiz history of a deck, newest first |
| `GET /api/quizzes/{id}` | Questions and saved answers; `result` is null until graded |
| `PUT /api/quizzes/{id}/answers/{questionId}` `{values}` | Save one answer without grading |
| `POST /api/quizzes/{id}/submit` `{answers?}` · `/abandon` | Grade it (once) · give it up |

Answer `values`: the typed text for a basic card, one value per gap for cloze, the option index (`"0"`, `"1"`, …) for multiple choice.

### Statistics

| Endpoint | Purpose |
|---|---|
| `GET /api/stats/overview?days=&deckId=&timeZone=` | Due cards, streak, review totals, card states, quiz results, per-deck figures for the last `days` (1–365, default 30) |
| `GET /api/stats/heatmap?deckId=&timeZone=` | Reviews per local day for the last 26 weeks |
| `GET /api/stats/weak-topics?days=&deckId=&timeZone=` | Sections and tags with the lowest average grade |

### Study groups

| Endpoint | Who | Purpose |
|---|---|---|
| `GET` · `POST /api/groups` `{name}` | any student | Own groups · create one (you become owner) |
| `POST /api/groups/join` `{code}` | any student | Join with a code (10 attempts per minute) |
| `GET /api/groups/{id}` · `/leaderboard` | members | Members and shared decks · ranking by reviews since Monday (UTC) |
| `PUT` · `DELETE /api/groups/{id}` · `POST /api/groups/{id}/join-code` | owner | Rename · delete · replace the code |
| `POST /api/groups/{id}/leave` · `DELETE /api/groups/{id}/members/{userId}` | member · owner | Leave · remove a member |
| `POST /api/groups/{id}/decks` `{deckId}` · `DELETE /api/groups/{id}/decks/{deckId}` | members | Share an own active deck · stop sharing (own deck, or any as owner) |
| `GET /api/groups/{id}/decks/{deckId}` | members | Read-only view of a shared deck (accepted cards only) |
| `POST /api/decks/{id}/copy` | members | Copy a shared deck into own decks (once) |

### Import and export

| Endpoint | Purpose |
|---|---|
| `GET /api/decks/{id}/export?format=json\|csv` | Download an own deck |
| `POST /api/decks/import` (multipart: `file`, `deckId?`, `title?`, `dryRun`) | Import `.json` or `.csv` into a new deck or an own one. `dryRun=true` only checks and answers 200 with a preview; a real import answers 201 |

The file formats are described in the [user manual](manuals/user-manual.md#13-import-and-export).

### Administration (role `Admin`)

| Endpoint | Purpose |
|---|---|
| `GET /api/admin/users?search=&blocked=&role=&page=&pageSize=` · `GET /api/admin/users/{id}` | Accounts (paged) · one account |
| `POST /api/admin/users/{id}/block` · `/unblock` | Block (ends sessions, cancels generations) · unblock; 409 for yourself |
| `POST /api/admin/users/{id}/two-factor/reset` | Remove a lost second factor (ends sessions); 409 for yourself |
| `PUT /api/admin/users/{id}/quota` `{dailyAiQuota}` | AI cards per day, 0–1000, `null` = default |
| `GET /api/admin/ai` | Provider, approved models and whether they are installed, limits, jobs now |
| `GET /api/admin/usage?days=` | Generated cards, time and tokens per day and model; size of the system |
| `GET /api/admin/audit?action=&outcome=&userId=&from=&to=&page=&pageSize=` | Audit log, newest first |

## Limits

| Limit | Default | Setting |
|---|---|---|
| Upload size | 10 MB per file | fixed |
| Storage | 500 MB of uploads per student | `Documents:MaxStorageMbPerStudent` |
| PDF pages / extracted characters | 300 / 2 000 000 | `Documents:MaxPdfPages`, `Documents:MaxTextCharacters` |
| Pasted text | 20–200 000 characters | fixed |
| Import file | 5 MB, 2000 cards | fixed |
| Cards per generation | 30 | `Ai:MaxCardsPerJob` |
| AI cards per student and UTC day | 200 | `Ai:DailyCardQuota`, per account by an administrator |
| Quiz length | 1–50 questions | fixed |
| Group size | 50 members | fixed |
| Sign-in and registration | 10 per IP and minute | `RateLimiting:CredentialsPerMinute` |
| Group joins | 10 per student and minute | `RateLimiting:JoinsPerMinute` |
