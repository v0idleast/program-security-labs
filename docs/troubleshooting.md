# Troubleshooting

Problems that can happen when installing, starting or using StudyForge, with their cause and remedy. Commands assume macOS or Linux with
a POSIX shell and the repository root as the current folder. Messages in *italics* are the exact texts the application shows.

## Contents

- [Start-up](#start-up)
- [AI and Ollama](#ai-and-ollama)
- [Study materials](#study-materials)
- [Database](#database)
- [Accounts and sign-in](#accounts-and-sign-in)
- [Import and export](#import-and-export)
- [Browser](#browser)
- [Collecting information for a bug report](#collecting-information-for-a-bug-report)

## Start-up

| Symptom | Cause | Remedy |
|---|---|---|
| `Port 5173 is already in use` or `address already in use … 5080` | Another StudyForge, or another program, listens on the port. The ports are fixed on purpose | `lsof -nP -iTCP:5080 -iTCP:5173 -sTCP:LISTEN` shows the process. Stop the other StudyForge with Ctrl+C in its terminal; otherwise stop the other program or start the API on another port (`ASPNETCORE_URLS`) and point Vite at it (`STUDYFORGE_API_URL`) |
| `error: .NET SDK 10 is required` / `npm not found` | Prerequisite missing or not on `PATH` | Install .NET SDK 10.0.100+ and Node.js 24+; check with `dotnet --version` and `node --version` |
| `A compatible .NET SDK was not found` | An SDK older than `backend/global.json` asks for | Install .NET SDK 10.0.100 or a newer 10.0 feature band |
| `Jwt:SigningKey is not configured` | Started outside Development without a key | Set `Jwt__SigningKey` to a random value of at least 32 bytes (see [configuration](configuration.md#authentication-and-security)) |
| `Jwt:SigningKey must be at least 32 bytes long` | Key too short | Use `openssl rand -base64 48` |
| Start stops with `Ai settings are out of range …` or `Ai:Ollama:BaseUrl must be a http(s) address on this computer` | A setting outside its allowed range; Ollama address not loopback | Correct the named setting; Ollama must be addressed as `localhost`/`127.0.0.1` |
| Start stops with `… model '…' is not allowed` | A cloud model (`…-cloud`, `…:cloud`) or an empty name in `Ai:Ollama:Models` | Use local model names only |
| `npm ci` fails | No network on the first start, or an old npm | Run the first start with a connection; afterwards everything works offline |
| `warn:` lines "… from migration 'AddDocuments' cannot be executed in a transaction …" on the first start or after an update | EF Core warns that SQLite rebuilds some tables outside a transaction | Expected and harmless: before changing an existing database StudyForge copies it and restores the copy if the update is interrupted |
| The web app opens but every page shows an error, or sign-in fails at once | The API is not running or stopped at start (Vite proxy errors appear in the terminal) | Read the first lines of the API output in the terminal; `curl http://localhost:5080/api/health` must answer `Healthy` |

## AI and Ollama

StudyForge works without AI: when Ollama cannot be used, the Generate dialog says so and offers rule-based cards, and a running generation
falls back to rules with the reason shown on the material.

| Symptom | Cause | Remedy |
|---|---|---|
| *Ollama is not running, so the AI model cannot be used.* | Ollama is not started, or listens on another address | `OLLAMA_NO_CLOUD=1 ollama serve` (or start the Ollama app); check `curl http://127.0.0.1:11434/api/version`. Then "Check again" in the dialog |
| *The AI model qwen3:8b is not installed in Ollama.* / model shown as "Not installed" | Model not downloaded, or another name or tag | `ollama list`; with a connection `ollama pull qwen3:8b` (5.2 GB) or `ollama pull qwen3:4b` (2.5 GB) |
| *The AI model took too long to answer.* | First request loads the model (10–20 s), the computer is busy, or memory is short and the system swaps | Generate one or two cards first to warm the model up; close other large programs; use `qwen3:4b`; raise `Ai:Ollama:RequestTimeoutSeconds` |
| *Ollama reported an error …* | Ollama could not run the model (out of memory, damaged download) | Check Ollama's log; `ollama run qwen3:4b "hello"` from a terminal shows the real error; re-pull the model |
| Generation ends as "rule-based" with few or no cards | Rules only find definitions ("X is a …") and cannot write multiple-choice questions | Use AI, or write cards by hand |
| Fewer cards than requested | Short text: repeated and ungrounded cards are removed | Ask for fewer cards, or add more material |
| *Cards are already being generated for you …* | One job per student | Wait, or cancel the running job on its material |
| AI limit reached | `Ai:DailyCardQuota` AI cards per UTC day | Wait until midnight UTC, use rule-based cards, or ask an administrator for a higher limit |
| Generation slow on Ukrainian text | Cyrillic needs more tokens; 20 cards of a dense text can take over 5 minutes with `qwen3:8b` | Choose `qwen3:4b`, or generate in smaller batches |

## Study materials

| Message | Cause | Remedy |
|---|---|---|
| *This PDF has no text layer — it looks like a scanned document …* | Scanned PDF (images only) | Use a PDF with selectable text, or OCR it with another program first |
| *The PDF is password-protected …* | Encrypted PDF | Remove the password and upload again |
| *The PDF file is damaged or cannot be read.* / *The document is damaged or too complex to be read.* | Damaged or deliberately hostile file; the reader process crashed or exceeded its memory | Re-export the document from its source program; the server itself is not affected |
| *Processing took too long …* | Over `Documents:ProcessingTimeoutSeconds` | Split the document |
| *The PDF has N pages; at most 300 pages are supported …* / *The document is too long …* | Over `Documents:MaxPdfPages` or `Documents:MaxTextCharacters` | Split the document |
| *No text was found in this document.* | Empty document or only images | Paste the text instead |
| Upload refused: wrong type, or type does not match the content | Only PDF, DOCX, TXT and Markdown are accepted, and the extension must match the content (a renamed `.pptx` or `.doc` is refused) | Save as PDF or DOCX |
| Upload refused: larger than 10 MB, or storage full | File limit, or `Documents:MaxStorageMbPerStudent` reached | Split the file; delete materials you no longer need |
| *Processing was interrupted several times …* | The server stopped three times while reading this material | Retry; if it repeats, use a smaller or simpler file |
| *The uploaded file is missing …* | The file was removed from the upload folder outside the application | Delete the material and upload it again |
| Headings of a DOCX are not recognised | Only Word heading *styles* count, not bold text | Apply Heading 1/2/3 styles in Word |

Sample files for trying each case are in [`samples/`](../samples/README.md).

## Database

| Symptom | Cause | Remedy |
|---|---|---|
| *Another StudyForge server is starting with the same database …* | Two servers on one database | Stop the other one. One server per database |
| *The database was made by a newer version of StudyForge …* | An older program started on a newer database | Start the newer version, or restore a backup made with this version |
| *Updating the database failed. Nothing was changed: it has been restored from the copy made before (…)* | A migration failed | The database is as before. Report the error with the log; keep the named copy |
| The server was killed during an update | Power loss, `kill -9` | Just start again: the copy is put back automatically and the update repeats |
| `database is locked` in the log | Another program (e.g. a database browser) holds a write lock | Close the other program. StudyForge itself waits and retries |
| Disk filling with `studyforge-backup-*.db` | A copy is made before every schema update and never deleted | Delete old copies when the server is stopped and the current database works; keep the newest |
| Data "gone" after switching between `run-dev.sh` and `run-demo.sh` | They use different databases | Normal data: `backend/src/StudyForge.Api/studyforge.db`; demonstration: `demo-data/studyforge-demo.db` |

Backup and restore: [operator manual](manuals/operator-manual.md#6-backup-and-restoration).

## Accounts and sign-in

| Message | Cause | Remedy |
|---|---|---|
| *Invalid email or password.* | Typing error, or no such account (the answer is the same on purpose) | Check the email; there is no self-service reset |
| *Too many failed sign-in attempts. Try again in a few minutes.* | 5 wrong passwords: locked for 15 minutes | Wait |
| HTTP 429 at sign-in or registration | More than 10 attempts from one address in a minute | Wait a minute |
| *This account is blocked. Contact an administrator.* | An administrator blocked it | An administrator unblocks it under Admin → Accounts |
| *Your session has expired. Please sign in again.* | Refresh token older than 7 days, revoked by sign-out elsewhere, or a copied token was detected | Sign in again |
| No "Admin" link after signing in | The account is not an administrator. Roles cannot be changed in the app | Create an administrator from configuration: [system programmer manual](manuals/system-programmer-manual.md#7-first-administrator) |
| "Turn on two-factor sign-in first" under Admin | Administrators need a second factor | Account → Two-factor sign-in → Turn on |
| Right code is refused | The clock of the phone or the computer is wrong, or the code was already used | Set the time automatically; wait for the next code |
| Phone lost | | Sign in with a recovery code; without one an administrator uses *Reset two-factor* |
| No code works after moving the database to another computer | The key file was not copied | Put the copy of `~/.studyforge/master.key` in place, or use a recovery code |
| *The key file … is missing* at the start | Encrypted files exist, but not their key | Put your copy of the key file back. There is no other way to read them |
| *Other accounts of this computer can read the key file* | Its rights were changed | Run the `chmod 600` command from the message |
| *The stored file was damaged or changed on the server* | The file was changed on the disk, or comes from a version before encryption | After an update: `--encrypt-uploads`; otherwise upload it again |
| Administrator password lost | No password reset exists | Seed another administrator with a new email, as above |
| Seeding did nothing; log says the email already has an account | Existing accounts are never promoted | Use an email without an account |

## Import and export

| Message or symptom | Cause | Remedy |
|---|---|---|
| File refused as a whole (unknown type, damaged, wrong encoding, no column names, more than 2000 cards, larger than 5 MB) | Nothing is saved | Fix the file; split large decks |
| "Row N: answer: This field is required." | A card row is incomplete | The other cards can still be imported; fix the row and import it later |
| Cards reported as duplicates | Same kind, front and back as a card in the file or the deck (case and spacing ignored) | Nothing to do: duplicates are skipped by design |
| Text starts with an apostrophe in Excel | Protection against formulas (`=`, `+`, `-`, `@`) | Keep it; StudyForge removes it again on import |
| Ukrainian letters broken after editing a CSV in Excel | Saved in an unexpected encoding | StudyForge reads UTF-8, UTF-16 and Windows-1251; choose "CSV UTF-8" in Excel if possible |
| Cards say "From a file, not verified" | Provenance in a file is only a claim | Expected after any import |

## Browser

| Symptom | Cause | Remedy |
|---|---|---|
| Page looks old or behaves strangely after an update | The browser cached an older bundle, or the API and web app are different versions | Reload with cache bypass (Shift+Reload); restart `run-dev.sh` after pulling so both parts are rebuilt |
| Signed out after every API restart | No `Jwt__SigningKey` in Development: tokens of the previous run are refused, the refresh cookie normally renews them. A missing cookie (private window, blocked cookies) forces a new sign-in | Allow cookies for `localhost`; set a fixed `Jwt__SigningKey` |
| Two tabs, one signs out | Sign-out revokes the session for all tabs of this browser | Expected |
| Dates or "today" look shifted | Days follow the browser's time zone; AI limit, leaderboard and administration use UTC | Expected; check the computer's time zone |
| Dark mode does not follow the system | A theme chosen with the moon/sun button is remembered | Choose again with the button |

## Collecting information for a bug report

1. The exact message, the time and what you did.
2. The API output in the terminal around that time (it holds no passwords, tokens or texts). Problem answers carry a `traceId` that also
   appears in the log.
3. `curl -s http://localhost:5080/api/health`
4. Versions: `git rev-parse --short HEAD`, `dotnet --version`, `node --version`, `ollama --version`.

Never attach the database, uploaded files, cookies or tokens: they contain personal data.
