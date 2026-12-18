# StudyForge — Operator manual

For the person who runs an installed StudyForge day to day: starting and stopping, routine checks, the local AI service, accounts and
limits, the audit log, backups, support for students and what to do when something goes wrong. Installation and configuration are in
the [system programmer manual](system-programmer-manual.md).

Commands are run in a terminal (bash or zsh) in the StudyForge folder. Administration tasks are done in the browser, signed in with an
administrator account.

## Contents

1. [Starting and stopping](#1-starting-and-stopping)
2. [Routine checks](#2-routine-checks)
3. [Local AI availability](#3-local-ai-availability)
4. [Accounts: blocking and AI limits](#4-accounts-blocking-and-ai-limits)
5. [Audit log](#5-audit-log)
6. [Backup and restoration](#6-backup-and-restoration)
7. [Import and export support](#7-import-and-export-support)
8. [Failure recovery](#8-failure-recovery)
9. [Incident procedures](#9-incident-procedures)
10. [Demonstration mode](#10-demonstration-mode)
11. [Operator checklist](#11-operator-checklist)

## 1. Starting and stopping

### Start

| Order | What | Command | Ready when |
|---|---|---|---|
| 1 (optional) | Ollama, for AI cards | `OLLAMA_NO_CLOUD=1 ollama serve` (own terminal), or the Ollama app | `curl -s http://127.0.0.1:11434/api/version` answers |
| 2 | StudyForge | `./scripts/run-dev.sh` | the terminal shows `Now listening on: http://localhost:5080` and Vite's `Local: http://localhost:5173/` |

Then check `curl -s http://localhost:5080/api/health` → `"status":"Healthy"`, and open http://localhost:5173.

Order does not matter technically: StudyForge starts without Ollama and notices it when it appears.

### Stop

Press **Ctrl+C** in the StudyForge terminal. The script stops the API and the web server together. Running work is safe:

- A material being read is queued again at the next start (at most three interruptions per material).
- A card generation continues at its next step after the next start; drafts already made are kept.
- Reviews and quiz answers are saved when they are sent; nothing is held only in memory.

Stop Ollama afterwards with Ctrl+C in its terminal (or quit the app). Do not stop StudyForge with `kill -9` unless it does not react: even
then nothing is lost, but the next start has more to recover.

### Restart

Stop, wait until the terminal prompt returns, start again. Students stay signed in: the web page renews its session by itself. Check that
nothing still listens before starting again:

```bash
lsof -nP -iTCP:5080 -iTCP:5173 -sTCP:LISTEN
```

## 2. Routine checks

| Check | How | Expected |
|---|---|---|
| Server healthy | `curl -s http://localhost:5080/api/health` | `{"status":"Healthy",…,"checks":{"database":"Healthy"}}` |
| AI ready (if used) | **Admin → AI and usage** | "Available", models "Installed" |
| Failures in the log | Scroll the StudyForge terminal | no `fail:` lines. EF Core's "cannot be executed in a transaction" warnings on the first start or after an update are expected |
| Disk space | `df -h .` and `du -sh backend/src/StudyForge.Api/uploads` | enough room for uploads and a database copy |
| Backup made | look in your backup folder | today's (or this week's) copy exists |
| Unusual activity | **Admin → Audit log**, outcome *Refused*; failed sign-ins | nothing unexpected |

![Administration: AI provider, models and usage](../screenshots/admin-ai.png)

The **AI and usage** page shows the provider and whether it answers, each approved model and whether it is installed, the default daily
limit, cards per generation, the time limit per request, jobs running now, AI and rule-based cards over a period, generation time and
tokens, and the size of the system (accounts, groups, decks, cards, materials, reviews).

## 3. Local AI availability

AI is optional. Without it students get rule-based cards and see why.

| Situation | What students see | Operator action |
|---|---|---|
| Ollama not running | Generate dialog: AI unavailable, rule-based offered; a running job finishes with rules and the reason | Start Ollama; students press **Check again** |
| Model not installed | Model shown as *Not installed* and cannot be chosen | `ollama pull qwen3:8b` (or `qwen3:4b`) while online |
| Slow answers / time-outs | *The AI model took too long to answer.*, fallback to rules | Close other heavy programs; recommend `qwen3:4b`; ask the system programmer to raise `Ai:Ollama:RequestTimeoutSeconds` |
| Computer short of memory | Very slow generation, swapping | Use `qwen3:4b` (about 4 GB instead of 6 GB) |

Useful commands:

```bash
ollama list          # installed models
ollama ps            # model currently loaded, memory, time until unloaded
curl -s http://127.0.0.1:11434/api/version
```

The first generation after a pause loads the model (10–20 s). Before a lesson or demonstration, generate one or two cards to warm it up.
One generation runs at a time; others wait in the queue.

## 4. Accounts: blocking and AI limits

**Admin → Accounts** lists all accounts with search by name or email and filters by status and role.

![Administration: accounts](../screenshots/admin-users.png)

| Action | Effect |
|---|---|
| **Activity** | Opens the audit log filtered to this account |
| **Block** | Ends all of the student's sessions at once, cancels waiting and running generations (drafts stay), hides decks the student shared in groups. Data is kept |
| **Unblock** | The student can sign in again; shared decks are visible again. Old sessions and cancelled jobs do not come back |
| **AI limit** | AI cards per UTC day for this account, 0–1000; *default* follows `Ai:DailyCardQuota` (200). 0 means rule-based cards only. Applies at once, also to a running generation |

Rules that protect the installation:

- You cannot block yourself, and administrators cannot be created, demoted or deleted in the app; new administrators come from the
  server's configuration ([system programmer manual](system-programmer-manual.md#7-first-administrator)).
- Somebody who lost the phone and all recovery codes: make sure it is really them, then use **Reset two-factor** beside the account. The password is
  still needed. Your own second factor can be reset only by another administrator.
- There is no password reset, account deletion or role change in this version. A student who forgot the password needs a new account;
  their old data cannot be moved.
- Administrators never see students' decks, cards or materials.

## 5. Audit log

**Admin → Audit log** shows, newest first, who did what to which object, when, and whether it was done or refused. Filter by action, outcome
(*Done*, *Refused*) and date range; **Activity** on an account shows only its entries.

![Administration: audit log](../screenshots/admin-audit.png)

Recorded: registrations; sign-ins, including failed ones of existing accounts (unknown emails are not stored, because people sometimes type
a password there); card generations; deletion of decks, materials and groups; every administrative change (block, unblock, AI limit); and
administrative calls refused because the caller was not an administrator (the same refusal at most once a minute).

Entries hold ids and short facts, never passwords, tokens, lecture text, card text or file names. They cannot be changed or deleted in the
app and expire after `Audit:RetentionDays` (365 days by default).

Typical uses:

| Question | Filter |
|---|---|
| Who blocked this student, and when? | action *Account blocked* |
| Is somebody guessing passwords? | action *Sign-in*, outcome *Refused* |
| Who tried to open administration? | outcome *Refused* |
| How much AI did a student use? | account → **Activity**, or **AI and usage** |

## 6. Backup and restoration

Everything is in the database files and the upload folder (by default in `backend/src/StudyForge.Api/`):
`studyforge.db`, `studyforge.db-wal`, `studyforge.db-shm` and `uploads/`.

### Make a backup

With StudyForge stopped (most reliable):

```bash
BACKUP="../studyforge-backup-$(date +%Y-%m-%d-%H%M%S)"
mkdir -p "$BACKUP"
cp backend/src/StudyForge.Api/studyforge.db* "$BACKUP"/
[ -d backend/src/StudyForge.Api/uploads ] && cp -R backend/src/StudyForge.Api/uploads "$BACKUP"/
ls -l "$BACKUP"
```

While StudyForge runs (needs the `sqlite3` tool, standard on macOS):

```bash
BACKUP="../studyforge-backup-$(date +%Y-%m-%d-%H%M%S)"
mkdir -p "$BACKUP"
sqlite3 backend/src/StudyForge.Api/studyforge.db ".backup '$BACKUP/studyforge.db'"
[ -d backend/src/StudyForge.Api/uploads ] && cp -R backend/src/StudyForge.Api/uploads "$BACKUP"/
```

Verify it: `sqlite3 "$BACKUP/studyforge.db" "PRAGMA integrity_check;"` prints `ok`.

Keep several generations (e.g. the last 7 daily and 4 weekly), at least one on another disk, readable only by you: backups contain
emails, password hashes and lecture texts.

The server also copies the database automatically before every schema update (`studyforge-backup-<time>-<version>.db` next to it). These
copies are not a replacement for your own backups and are never deleted automatically; remove old ones while the server is stopped.

### Restore

1. Stop StudyForge (Ctrl+C) and check that port 5080 is free.
2. Keep the current state in case you need it: copy the current files somewhere else, as for a backup.
3. Replace the data, with `BACKUP` set to the folder to restore:

   ```bash
   rm -f backend/src/StudyForge.Api/studyforge.db backend/src/StudyForge.Api/studyforge.db-wal backend/src/StudyForge.Api/studyforge.db-shm
   rm -rf backend/src/StudyForge.Api/uploads
   cp "$BACKUP"/studyforge.db* backend/src/StudyForge.Api/
   [ -d "$BACKUP"/uploads ] && cp -R "$BACKUP"/uploads backend/src/StudyForge.Api/
   ```

4. Start StudyForge and check the health and a few accounts.

Always remove the old `-wal` and `-shm` files before copying a database back. Changes made after the backup are lost; students may need to
sign in again.

## 7. Import and export support

Students export and import decks themselves (see the [user manual](user-manual.md#13-import-and-export)). Typical questions:

| Question | Answer |
|---|---|
| "Can I move my whole account to another installation?" | Deck by deck: export each deck as JSON and import it there. Learning progress, statistics and materials are not transferred |
| "My CSV from Excel is refused" | Check the first row has column names (`question`, `answer` at least), the file is below 5 MB and 2000 cards. Semicolons and Windows-1251 are fine |
| "Some cards were skipped" | The preview lists duplicates and rows with errors and the reason; fix and import them again |
| "Why do imported cards say *From a file, not verified*?" | Who wrote a card is only a claim of the file; expected |
| "Text in Excel starts with an apostrophe" | Protection against spreadsheet formulas; StudyForge removes it again on import |
| A deck must be preserved before deleting an account's data | Sign in as the student is not possible for an administrator; ask the student to export it |

Exported files contain no ids, names or email addresses.

## 8. Failure recovery

| Failure | What StudyForge does by itself | What you do |
|---|---|---|
| Power loss or crash while running | At the next start: interrupted materials and generations continue; a half-done schema update is undone from its copy | Start it again; check health |
| Crash during a schema update | Puts the copy back and repeats the update | Start again. If the start stops with *Updating the database failed …*, keep the named copy and contact the system programmer |
| Ollama stopped during a generation | Rules finish the job, the reason is shown | Start Ollama for later jobs |
| A hostile or damaged document | Only the separate reader process fails; the material shows a reason | Nothing; ask the student for another file |
| Database file damaged | Health check fails or start stops | Restore the newest backup ([above](#6-backup-and-restoration)) |
| Upload folder lost | Materials report *The uploaded file is missing* | Restore `uploads/` from a backup; otherwise students delete and re-upload. Cards are not affected |
| Disk full | Saves fail with errors | Free space (old database copies, unused Ollama models), then restart |

## 9. Incident procedures

**A. StudyForge does not start**

1. Read the last lines in the terminal; the message names the problem.
2. Port in use → `lsof -nP -iTCP:5080 -iTCP:5173 -sTCP:LISTEN`; stop the old StudyForge (Ctrl+C in its terminal).
3. *Another StudyForge server is starting with the same database* → another instance uses the database; stop it.
4. *The database was made by a newer version* → run the newer version or restore an older backup.
5. Configuration error (`Jwt:SigningKey …`, `Ai settings are out of range …`) → contact the system programmer.
6. Otherwise see [troubleshooting](../troubleshooting.md).

**B. A student's account may be misused** (unknown sign-ins, unexpected changes)

1. **Admin → Accounts** → find the account → **Block**. All its sessions end at once.
2. Look at its entries in the **Audit log** (sign-ins, generations, deletions).
3. Tell the student. There is no password change in the app: the student registers a new account and moves decks via export/import, or the
   account is unblocked after the situation is clarified.

**C. Somebody is guessing passwords**

Failed sign-ins of existing accounts appear in the audit log. Accounts lock for 15 minutes after five wrong passwords and each address may
try 10 times a minute, so no action is needed beyond watching; if one account is targeted, tell its owner.

**D. AI produces nonsense or is very slow**

Drafts are never studied until accepted, so no harm is done. Suggest `qwen3:4b` for speed or `qwen3:8b` for quality; check memory and
`ollama ps`. If needed, set an account's AI limit to 0 so it uses rules only.

**E. Data lost by a student ("my deck is gone")**

1. Check whether the deck is only **archived** (Decks → Archived).
2. Check the audit log for *Deck deleted* by that account.
3. Deleted decks cannot be restored individually. Restoring a backup brings back the whole installation to that time, including every other
   account — only do this for a serious, installation-wide loss.

**F. The administrator password is lost**

Create another administrator from configuration with a new email
([system programmer manual](system-programmer-manual.md#7-first-administrator)); the old account remains as it is.

## 10. Demonstration mode

`./scripts/run-demo.sh` starts StudyForge on separate demonstration data in `demo-data/` (accounts `student@demo.test`,
`friend@demo.test`, `admin@demo.test`, password `demo-pass-42`); `./scripts/run-demo.sh --reset` recreates it. The real database is not
touched and both cannot run at the same time (same ports). Before a presentation: reset, start Ollama, generate one card to load the model.

## 11. Operator checklist

| When | Task |
|---|---|
| Every start | Health check; AI status if AI is used |
| Daily | Backup; glance at the log for `fail:` lines |
| Weekly | Disk space; audit log for refusals and failed sign-ins; verify a backup with `PRAGMA integrity_check` |
| After an update | Health; remove old `studyforge-backup-*.db` copies once everything works |
| Before a demonstration | Reset demo data, start Ollama, warm up the model |
