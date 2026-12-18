# Hardening report

What was tested before StudyForge counts as finished, what was found and fixed, and what is knowingly left as it is.
Measured on 14 December 2026 on a MacBook Pro M4 with 16 GB, macOS 27, .NET 10.0.100, Ollama 0.40.19. All destructive tests used copies.

## Result

| Area | Result |
|---|---|
| Automated tests | 1212 backend tests (Domain 508, Application 356, Infrastructure 86, API 262) and 258 frontend tests; 20 complete backend runs in a row, half of them under CPU load, without a failure |
| Domain coverage | 81.6 % of lines with generated code, 95.8 % of handwritten lines (domain tests alone) |
| Authorization | all 70 routes checked automatically; no route gives access to another student's data |
| Known vulnerable packages | 0 (3 before) |
| Migrations | every earlier version and a copy of a real database: no row lost; 25 of 25 databases intact after killing the server during the update |
| Browsers | Chrome 158, the WebKit engine of macOS 27 (Safari 27), Gecko 144 (Firefox engine): the whole walk passes at 1280 px and 375 px, light and dark |
| Accessibility | axe (WCAG 2.2 AA rules and best practices): 0 findings in 144 checks: 21 pages and 15 dialogs or states, at 1280 and 375 px, in both themes |
| Offline | with Wi-Fi off: build, demonstration data, the whole browser walk, extraction, 12 AI cards with both models, reviews and statistics; no connection left the computer |

## Bugs and vulnerabilities fixed

Severity is for this application: a local server with a few accounts.

| # | Severity | Found | Fixed |
|---|---|---|---|
| 1 | High | A Word file of 930 bytes (3000 nested tables) ended the whole server with a stack overflow; a PDF with a deep page tree did the same, another PDF froze it for minutes | PDF and Word files are read in a process of their own with time and memory limits and without the server's environment variables |
| 2 | High | Three packages with published vulnerabilities (Identity, Bcl.Cryptography) | Updated to 10.0.16, the indirect one is pinned |
| 3 | Medium | One refresh token used twice at the same moment gave two sessions, so a copied token could stay unnoticed | The token row can be revoked only once; the second request fails |
| 4 | Medium | Signing out while another tab refreshed left a session alive | Signing out follows the exchanged token |
| 5 | Medium | Quiz grading accepted opposites and other words: 40 of 71 new test answers were judged wrongly, e.g. *decreases* for *increases*, *vitamin B* for *vitamin A*, *lactose* for *lactase*, *can't* for *can* | Every word must match; differences known to change the meaning are refused |
| 6 | Medium | A crash during a database update could leave a half-changed database, or a lock that stops every later start | Copy before the update, automatic restore, consistency check, only one server at a time |
| 7 | Medium | Generation of a blocked account went on; its shared decks stayed visible | Jobs are cancelled and the model request is aborted; decks are hidden until the account is unblocked |
| 8 | Medium | Cards of a long document came only from its beginning (20 cards about 16 of 247 sections) | Passages are taken at even distances over the whole document |
| 9 | Medium | Text of deleted cards stayed readable in old quizzes; deleting a deck removed its results from the statistics | Text goes, numbers stay: one rule for cards, decks, reviews and quizzes |
| 10 | Medium | "Today" started at UTC midnight for reviews and at local midnight for statistics; on the 25-hour day a card could be due twice | One calendar from the browser's time zone for queue, daily limit, streak and charts |
| 11 | Low | An imported file could claim "AI · qwen3:8b" | Shown as "From a file, not verified: …", also in copies |
| 12 | Low | Deleting or registering the same thing twice at once answered 500 | 409 |
| 13 | Low | The audit log grew without limit, and refused administrative changes were not in it | Deleted after 365 days (configurable, at least 30); refusals recorded at most once a minute |
| 14 | Low | Uploads had no limit per student | 500 MB, configurable |
| 15 | Low | Dialogs with a preselected field did not give the focus back; focus could leave a dialog while saving | Fixed and tested |
| 16 | Low | Destructive text buttons were grey | Red, with a variant of their own |
| 17 | Low | A server restart signed the student out of the open page | The session is kept and can be continued |

Also added: window titles per page, focus moves to new content, "Skip to content", arrow keys in tabs, reduced motion, contrast fixes, 50 cards per page
in long lists, a smaller start bundle (492 → 410 kB, 127 kB compressed).

## Security checks

- **Every route** is listed from the running server and called without sign-in (401), by a student on administration (403), and by another student and
  an administrator with the real ids of somebody else's decks, cards, materials, jobs, quizzes and groups (404). A new route without protection fails this test.
- **Sessions**: rotation, theft detection, lockout after 5 attempts, blocking during a refresh, unblocking brings nothing back. 8 rounds of simultaneous requests each.
- **Uploads**: path traversal, NUL in names, wrong type, honest and lying ZIP bombs, XML entity bomb, 6000 ZIP entries, encrypted, truncated, scanned and empty
  files, 13 prepared PDFs (loops, deep nesting, 1 GB when unpacked). All fail with a message or are read; the server kept answering in milliseconds.
- **Spreadsheets**: 13 cards with formulas (`=`, `+`, `-`, `@`, `=HYPERLINK`, `=cmd|…`, after `;`, tab and line break) exported and opened in Microsoft Excel:
  all shown as text, Ukrainian intact.
- **Audit log and server log** hold no passwords, tokens, texts or titles.
- **Secrets**: the working tree and the whole Git history were searched for keys, tokens and passwords; only test and demonstration values exist.
- **Paid service**: Claude needs the provider setting, a switch and a key. Ollama is accepted only at an address of this computer and only with approved, local models.
- **Planted defects**: 17 deliberate bugs (missing owner or role check, an open endpoint, no token guard, blocking without cancelling, text surviving deletion, UTC days, no restore, …) were each caught by at least one test

## Migration and recovery

- Fresh database; databases of all 10 earlier versions with data; a copy of a real database (21 tables equal by checksum, upload unchanged).
- The server was killed with `kill -9` at 25 moments of an update with 100 000 reviews, 15 times in the middle: after the next start all rows were there every time.
- A failing update, a missing copy, a newer database and a second server are refused with a clear message.
- Workers: restart, cancellation, a database locked for 3 seconds during a save, jobs known only to the database: nothing lost, nothing made twice.
- Backup and restore as described in the README, after a hard kill: complete.

## Documents and AI

| Document | Text ready after |
|---|---|
| PDF, 158 pages, English | 1.2 s |
| PDF, 231 pages, 689 000 characters | 2.0 s |
| PDF, 18 pages, Ukrainian | 0.7 s |
| DOCX, 12 000 paragraphs | 0.3 s |
| TXT, 1.9 million characters, UTF-8 or Windows-1251 | 0.1 s |

20 cards of three kinds, with other programs open:

| Text | `qwen3:8b` | `qwen3:4b` | Target |
|---|---|---|---|
| English manual, 158 pages | 111 and 129 s, first drafts after 18 s | 72 s, first after 10 s | 180 s |
| Ukrainian lecture, 2 pages | 166 s, first after 38 s | – | 300 s |
| Ukrainian legal text, 18 pages | **343 s**, first after 38 s | 174 s, first after 23 s | 300 s |

No request was cut (`truncated = 0` in Ollama's log; longest prompt 2285 of 8192 tokens). Cancelling took 10 ms and kept the drafts. When Ollama was
killed in the middle of a job, rules took over with the reason shown. Facts are not checked by the program: every draft must be read by the student.

## Performance

5000 cards in 22 decks, 100 000 reviews, 400 quizzes; 30 requests each, over HTTP:

| Request | Median | 95 % | Target |
|---|---|---|---|
| Review queue, all decks | 10 ms | 11 ms | 300 ms |
| Grade a card | 1 ms | 2 ms | 300 ms |
| Deck list / deck details | 2 / 1 ms | 2 ms | |
| Cards of a deck with 2000 cards (1.8 MB) | 22 ms | 27 ms | |
| Statistics, 30 / 365 days | 53 / 193 ms | 63 / 322 ms | |
| Weakest topics, 365 days | 363 ms | 374 ms | |
| Start a quiz of 50 questions from 2000 cards | 44 ms | – | |
| Import 2000 cards | 145 ms | – | |

The web app sends no requests while nothing is being processed.

## Accepted limitations

| Severity | Limitation |
|---|---|
| Medium | No password reset or change. A lost administrator password needs another administrator from the server's configuration |
| Medium | Typed quiz answers are compared by spelling: synonyms, abbreviations and another word order count as wrong, and two real words that differ by a letter can still be mixed up. The app says so |
| Medium | A small local model makes mistakes; draft review is mandatory |
| Medium | 20 cards from a dense Ukrainian text can take longer than 5 minutes with `qwen3:8b`; `qwen3:4b` is the faster choice |
| Low | Safari itself could not be automated (it needs a setting of the user); its engine was tested. Firefox is not installed; its engine was tested in another browser |
| Low | Excel without a licence cannot save, so a file saved by Excel was not imported again. Its formats (semicolons, Windows-1251, UTF-16) are covered by tests |
| Low | The registration form tells whether an email has an account; attempts are limited |
| Low | Two reviews of new cards sent at the same moment can exceed the daily limit of new cards by one |
| Low | One server per database. Days of the AI limit, the leaderboard and administration are UTC on purpose |
| Low | Copies made before database updates are not deleted automatically |
