# Threat model

Version 1.4, 2026-12-18. Method: STRIDE per element. Owner: Vladyslav Yampol.

## 1. Scope

**Covered by this one model:** the running StudyForge (web client, API server with its background workers, document reader), its use of a
local Ollama server, its data, configuration and backups, and the way from the developer's computer through GitHub to a new version.
One model is enough because all parts run on one computer and share the same data stores.

**Not covered:** the inside of GitHub, NuGet, npm and Ollama; the operating system and the browser; physical protection of the computer; the
optional paid Claude service, which is switched off by default (turning it on needs a new version of this model); hosting on the internet.

**Assumptions:** the operator's computer account is protected and not shared; the server listens on this computer only; students do not trust
each other.

**What is protected:** lecture texts and cards, emails and password hashes, sessions and the signing key, learning history, the audit log, the
source code, and the ability to study at any time.

Rules of development and operation are in the [security policy](SECURITY_POLICY.md), rules for personal data in the
[privacy policy](PRIVACY_POLICY.md). They are not repeated here.

## 2. Data flow diagram

Dashed frames are trust boundaries.

```mermaid
flowchart LR
    E1([E1 Student])
    E2([E2 Administrator])
    E3([E3 Operator])
    E4([E4 Developer])
    E5([E5 GitHub, registries,<br/>model library])
    subgraph TB0 [TB1 · Computer that runs StudyForge]
        subgraph TB2 [TB2 · Browser]
            P1(P1 Web client)
        end
        subgraph TB3 [TB3 · Server process]
            P2(P2 API server)
        end
        subgraph TB4 [TB4 · Child process]
            P3(P3 Document reader)
        end
        subgraph TB5 [TB5 · Other program]
            P4(P4 Ollama)
        end
        D1[(D1 Database)]
        D2[(D2 Uploads)]
        D3[(D3 Backups)]
        D4[(D4 Configuration, secrets)]
        D6[(D6 Log files)]
    end
    D5[(D5 Source repository)]
    E1 <-- F1 --> P1
    E2 <-- F2 --> P1
    P1 <-- F3 --> P2
    P2 <-- F4 --> P3
    P2 <-- F5 --> P4
    P2 <-- F6 --> D1
    P2 <-- F7 --> D2
    D4 -- F8 --> P2
    P2 -- F12 --> D6
    D1 & D2 <-- F9 --> D3
    E3 -. starts, makes backups .-> D3
    E4 -- F10 --> D5
    E5 -- F11 --> D5 & P2 & P4
    classDef default fill:#fff,stroke:#333,color:#111
    classDef boundary fill:none,stroke:#b00,stroke-dasharray:6 4
    class TB0,TB2,TB3,TB4,TB5 boundary
```

| ID | Type | Element |
|---|---|---|
| E1 | External entity | Student (and a visitor who has not signed in) |
| E2 | External entity | Administrator |
| E3 | External entity | Operator: starts the server, makes backups |
| E4 | External entity | Developer |
| E5 | External entity | GitHub, package registries, model library |
| P1 | Process | Web client in the browser |
| P2 | Process | API server with its background workers |
| P3 | Process | Document reader (child process) |
| P4 | Process | Ollama model server |
| D1 | Data store | SQLite database |
| D2 | Data store | Folder of uploaded files |
| D3 | Data store | Backups and copies made before updates |
| D4 | Data store | Configuration and secrets (environment) |
| D5 | Data store | Source repository |
| D6 | Data store | Log files |
| F1 | Data flow | E1 ↔ P1: sign-in data, files, answers, exported decks |
| F2 | Data flow | E2 ↔ P1: account management, usage, audit log |
| F3 | Data flow | P1 ↔ P2: HTTP /api with access token and refresh cookie |
| F4 | Data flow | P2 ↔ P3: file bytes in, text out (pipes) |
| F5 | Data flow | P2 ↔ P4: prompt with lecture text, generated cards |
| F6 | Data flow | P2 ↔ D1: accounts, cards, history, audit log |
| F7 | Data flow | P2 ↔ D2: uploaded files |
| F8 | Data flow | D4 → P2: settings and signing key at start |
| F9 | Data flow | D1, D2 ↔ D3: backup and restore by E3 or the server |
| F10 | Data flow | E4 → D5: commits over SSH |
| F11 | Data flow | E5 → D5, P2, P4: packages, CI actions, models |
| F12 | Data flow | P2 → D6: events with time, user, address and result |

## 3. Categories checked for each type

| Type | Categories | Why |
|---|---|---|
| Process | S, T, R, I, D, E | It acts, so everything can happen to it |
| External entity | S, R | It can be imitated or deny an action; its inside is out of scope |
| Data flow | T, I, D | Data on the way can be changed, read or stopped |
| Data store | T, I, D | Data at rest can be changed, read or made unavailable |

S – spoofing, T – tampering, R – repudiation, I – information disclosure, D – denial of service, E – elevation of privilege.

## 4. Adversaries

| ID | Adversary | Access at the start | Goal |
|---|---|---|---|
| A1 | Visitor without an account | Reaches the port from the same computer or, if the server was opened to it, from the network | Guess passwords, register, overload the server |
| A2 | Student | Own account; every request of the API, including ones the interface never sends | Read or change other students' data, become administrator, exhaust resources |
| A3 | Group member | As A2, plus the shared decks and the member list of the group | See more than was shared |
| A4 | Administrator who is dishonest, or whose session was stolen | Accounts, usage, limits, audit log | Block people, hide own actions, reach learning content |
| A5 | Person with access to the computer or a backup | Another account of the computer, or a stolen disk or copy | Read texts and password hashes, change the database |
| A6 | Author of harmful content | A prepared PDF, Word or import file that a student uploads in good faith | Crash the server, run code, steer the model |
| A7 | Attacker of the supply chain | A package, a CI action, or the developer's GitHub account | Put code into the product |

Anybody who reaches the port can register, so A1 becomes A2 with one request. Threats of A2 are therefore judged as open to every visitor.

## 5. Threats

**Mitigated** – a control exists and was checked. **Partial** – a control exists, a realistic way remains. **Open** – no control.
**Accepted** – the risk stays, for the reason given. Names in `code style` ending in `Tests` are test classes, longer ones single tests.

| ID | Element / category | Adversary | Threat | Control, or what is missing | Status | Requirement |
|---|---|---|---|---|---|---|
| T-01 | E1/S, E2/S | A1 | Somebody guesses or reuses the password of a student or an administrator and signs in | Lock after 5 failures for 15 min, 10 attempts per minute and address, slow salted hash, frequent passwords refused; a code as second factor, which administrators need (`TwoFactorTests`, `AuthEndpointsTests`) | Mitigated | – |
| T-02 | E1/S, P1/S | A1 | A copied refresh token is used to continue a student's session | Token is single-use and stored only as a hash; using an old one ends all sessions; cookie is HttpOnly and SameSite=Strict (`Refresh_RotatesCookie_AndReuseOfOldCookieRevokesTheSession`) | Mitigated | – |
| T-03 | E1/R | A2 | A student denies having shared a deck, joined a group or exported cards | Sign-in, generation and deletion are in the audit log (`AuditTests`); sharing, membership and export are not | Partial | SR-03 |
| T-04 | E2/R | A4 | An administrator denies having blocked an account or changed a limit | The entry is saved in the same transaction as the change and no request can alter it (`NobodyCanChangeOrDeleteEntries`) | Mitigated | – |
| T-05 | E3/SR, D1/T, F6/T, D4/T, F8/T, D6/T, F12/T | A5 | Somebody who works under the operator's computer account changes the database, the logs or the settings and leaves no trace | Not preventable by the application: this account owns all its files. Assumption: the computer account is protected and not shared | Accepted | – |
| T-06 | E4/S | A7 | The developer's GitHub account is taken over and code is pushed in their name | SSH key per device with a verified host key. Two-factor sign-in of the account was not active on the date of this document | Open | SR-04 |
| T-07 | E4/R | A7 | The author name of a commit is not proof: anybody with write access can set it | One person has write access and GitHub records every push | Accepted | – |
| T-08 | E5/S, F11/T | A7 | A package or CI action is replaced by a harmful version under the same name | Versions are fixed centrally and npm checks hashes from its lock file. NuGet has no lock file, actions are named by a movable tag, known vulnerabilities are looked up only by hand | Partial | SR-05 |
| T-09 | P1/T, P1/E | A2 | Script hidden in a card, a name or an imported file runs in another person's page and acts with their rights | React escapes all text and raw HTML is never inserted. No Content-Security-Policy as a second barrier | Partial | SR-06 |
| T-10 | P1/T | A1 | A foreign page shows StudyForge in an invisible frame and steals clicks | The refresh cookie is not sent from another site, so the frame is usually signed out. Framing itself is not forbidden, and pages of other programs on localhost count as the same site | Partial | SR-06 |
| T-11 | P1/I | A5 | The access token is read from the browser's storage | It is kept only in memory for at most 15 min; the refresh token cannot be read by scripts (review of `client.ts`; cookie flags in `AuthEndpointsTests`) | Mitigated | – |
| T-12 | P1/E | A2 | A student changes the program in the browser to show the administration pages | Rights are checked only on the server: administration answers 403 to students (`AdminAccessTests`) | Mitigated | – |
| T-13 | P2/S | A2 | A forged or altered access token names another user or role | HMAC-SHA256 with one allowed algorithm and a key of at least 32 bytes; role and session stamp are compared with the account on every request (`Me_WithTamperedToken_Returns401`) | Mitigated | – |
| T-14 | P2/S | A2 | An outsider enters a group by guessing its code | About 8.5 × 10¹¹ random codes, 10 attempts per minute and student (`GuessingCodes_IsRateLimitedPerStudent`) | Mitigated | – |
| T-15 | P2/T | A2 | A request made by hand skips a rule, for example grades a card that is not due or accepts a rejected one | State changes only through methods of the entity; forbidden ones are refused (`CardLifecycleTests`) | Mitigated | – |
| T-16 | P2/T, F1/T | A6 | A card starts with a formula that runs when the exported file is opened in a spreadsheet | Such cells are written as text (`Csv_CannotRunFormulas_AndComesBackUnchanged`) | Mitigated | – |
| T-17 | P2/R | A1 | Attempts with unknown emails, copied refresh tokens and refused requests leave no trace, so an attack stays unnoticed | Every request is in the log with address, user and result, security events have names of their own, and `--monitor` counts them (`LoggingTests`, `LogMonitorTests`) | Mitigated | – |
| T-18 | P2/I | A2 | A student reads a deck, material or quiz of another one by its identifier | Every query is limited to the current user; a foreign id answers 404 (`EveryEndpointTests`, `DataIsolationTests`) | Mitigated | – |
| T-19 | P2/I | A3 | A group member sees drafts, schedules or materials behind a shared deck | Only accepted cards are shown; everything else stays closed (`Member_SeesAcceptedCardsOnly_AndNothingPrivate`) | Mitigated | – |
| T-20 | P2/I | A4 | An administrator reads what students learn | No administrative request returns decks, cards or materials (`Administrators_SeeNothingOfWhatStudentsLearn`) | Mitigated | – |
| T-21 | P2/I | A1 | The registration form tells whether an email has an account | Sign-in answers the same for wrong email and password, but registration must refuse a used email; confirmation by email would need an outside service. Attempts are limited | Accepted | – |
| T-22 | P2/I, D6/I, F12/I | A5 | Secrets or personal data get into the log | Only identifiers and addresses are logged, for 30 days and for the owner's eyes; a filter removes tokens and emails (`NoSecretsOrContent_GetIntoTheFiles`) | Mitigated | – |
| T-23 | P2/D, F3/D | A2 | Many expensive requests (statistics, export, quizzes) slow the server down for all | One generation per student and a daily AI limit, limits for uploads and imports. Ordinary requests are not limited | Partial | SR-08 |
| T-24 | P2/D | A1 | One visitor uses up the sign-in attempts of everybody | The web server now passes the visitor's address on, so people on different computers have limits of their own. On one computer they still share one | Partial | SR-08 |
| T-25 | P2/D | A1 | Wrong passwords are sent on purpose to keep somebody's account locked | Price of the protection against guessing; a lock lasts 15 min and open sessions go on | Accepted | – |
| T-26 | P2/E | A2 | A student makes themself administrator | No request changes a role; administrators come only from the server's environment (`Registering_NeverGivesAnotherRole`) | Mitigated | – |
| T-27 | P3/D, F4/D | A6 | A prepared file (archive bomb, endless nesting) stops the server | Reading in a child process with limits of time and memory (`HostileDocumentsTests`) | Mitigated | – |
| T-28 | P3/T, P3/I, P3/E, F4/I | A6 | An error in the PDF or Word library lets a file run code | The reader gets no environment variables and no keys, but it runs under the server's computer account and could open the database and the key file | Partial | SR-09 |
| T-29 | P4/S, F5/TI | A5 | Another program takes the port of Ollama, receives lecture text and returns false cards | Only a program already running on this computer can do it; cards are checked and stay drafts | Accepted | – |
| T-30 | P4/T | A6 | Instructions hidden in a lecture make the model write false or unwanted cards | Text is marked as data and cannot close its markers, answers are validated (`CardPromptBuilderTests`, `CardAnswerParserTests`). A believable wrong fact can pass; the student checks every draft | Accepted | – |
| T-31 | P4/R | A2 | It is unclear whether a card was written by a model, by rules or by a person | The origin is stored with the card and survives editing (`CardSourceTests`) | Mitigated | – |
| T-32 | P4/I, F5/I | A5 | Lecture text leaves the computer through a remote address or a cloud model | The server does not start with an address outside this computer or a cloud model (`AiSettingsTests`); the paid service needs a setting, a switch and a key | Mitigated | – |
| T-33 | P4/D, F5/D | A2 | The model is missing, busy or too slow | Time limit, one request at a time, then rules make the cards (`WhenTheAiIsUnavailable_RulesDoTheRest_AndTheReasonIsKept`) | Mitigated | – |
| T-34 | D1/I, D2/I, F6/I, F7/I | A5 | Another account of the same computer reads the database or the uploaded files | Everything the server creates is for its owner only (0600 / 0700), older files are closed at the start (`NewFiles_AreForTheirOwnerOnly`) | Mitigated | – |
| T-35 | D1/I | A5 | A stolen disk shows the emails, cards and extracted texts in the database | SQLite has no encryption of its own, and the server would need the key on the same computer. The policy requires disk encryption (SEC-6.8); passwords and tokens are only hashes | Accepted | – |
| T-52 | D2/I, D3/I, F9/I | A5 | Somebody reads a stolen backup or copied uploads | AES-256-GCM with keys that are not stored with them (`ABackup_ComesBackComplete_AndShowsNothing`, `StoredFiles_AreUnreadableOnTheDisk_AndExchangedOnesAreRefused`) | Mitigated | – |
| T-36 | D1/I, D3/I | A5 | Deleted texts can still be read in copies made before updates or in unused pages of the database file | Deletion removes the text from all tables (`HistoryRetentionTests`), but old copies are never deleted and free pages are not overwritten | Open | SR-12 |
| T-37 | D1/D, F6/D | A5 | The database is damaged by an interrupted update | Copy before the update, automatic restore, one server at a time (`MigrationTests`) | Mitigated | – |
| T-38 | D2/T, F7/T | A5 | An uploaded file is changed or exchanged on the disk and nobody notices | Its tag and name are checked before it is read (`StoredFiles_AreUnreadableOnTheDisk_AndExchangedOnesAreRefused`) | Mitigated | – |
| T-39 | D2/I | A2 | A prepared file name leads outside the upload folder | The server makes the names itself and refuses other paths (`InvalidKeys_AreRefused`) | Mitigated | – |
| T-40 | D2/D, F7/D | A2 | Uploads fill the disk | 10 MB per file, 500 MB per student (`Upload_BeyondTheStorageLimit_IsRefusedWithoutStoringTheFile`); one person can register many accounts | Partial | SR-08 |
| T-41 | D3/T, F9/T | A5 | A backup is damaged or altered and is used for a restore | Every part is authenticated and listed in an encrypted table of contents; all is checked before anything is written (`AChangedOrIncompleteBackup_IsRefused_AndNothingIsWritten`) | Mitigated | – |
| T-42 | D3/D, F9/D | A5 | The disk fails and there is no recent backup | Automatic backup every 24 hours once a folder is set, alert when it is missing or old, restore tried after a total loss (`BackupScheduleTests`, drill of 2026-12-18) | Mitigated | – |
| T-43 | D4/I, D5/I, F8/I | A7 | A signing key or password gets into the repository or a file that others can read | Secrets come from the environment, local files are in `.gitignore`, the history was searched once. No automatic search before a commit | Partial | SR-05 |
| T-44 | D5/T, F10/T | A7 | A change reaches `main` without review or passing tests | Policy rule V-2 and CI on every pull request; protection of `main` is available for the public repository but is not turned on | Partial | SR-04 |
| T-45 | F3/TI | A1 | The server is opened to a network without HTTPS and traffic is read or changed | It listens on this computer only and the manual requires HTTPS for anything else, but the program does not check it | Partial | SR-15 |
| T-46 | F3/T | A1 | A foreign website makes the browser send a request in the student's name | Requests need a token from the page's memory; the cookie is SameSite=Strict and limited to `/api/auth` (`Register_CreatesStudent_ReturnsAccessToken_AndSetsHardenedRefreshCookie`) | Mitigated | – |
| T-47 | F3/T | A1 | A foreign site points its own name at this computer and talks to the API as if it were local | It still has no token, but the server answers to any host name (`AllowedHosts` is `*`) | Partial | SR-06 |
| T-48 | E1/S, E2/S, P2/S | A1 | Somebody who knows the password tries out codes or uses a code they saw | Wrong codes count towards the lock and the right password does not clear the count; every code works once, also for simultaneous requests (`FiveWrongCodes_LockTheAccount_EvenWithTheRightPasswordInBetween`, `TheSameCodeTwiceAtOnce_GivesOneSession`) | Mitigated | – |
| T-49 | D1/I, D3/I | A5 | The secrets of the second factor are read from a copy of the database | They are encrypted with a key outside the database and bound to the account, recovery codes are hashes (`ATwoFactorSecret_WorksOnlyForItsAccount`) | Mitigated | – |
| T-50 | P2/D | A2 | The phone or the key file is lost and the owner cannot sign in any more | Ten recovery codes that do not need the key file; an administrator can reset the second factor (`AnAdministrator_HelpsSomebodyWhoLostEverything_ButNotThemselves`) | Mitigated | – |
| T-51 | P2/E | A4 | An administrator removes the second factor of somebody to take over their account | The password is still needed and not known to administrators; the sessions end and the audit log names the administrator (same test) | Mitigated | – |
| T-53 | D4/I, F8/I | A5 | The master key is read and opens backups and uploads | Own file with rights 0600, refused when others can read it, never in a backup or a log; it can be replaced (`TheKeyFile_IsForItsOwnerOnly_AndADamagedOneIsRefusedWithoutQuotingIt`, `AfterReplacingTheMasterKey_CodesAndUploadsStillWork`) | Mitigated | – |
| T-54 | D4/D | A5 | The key file is lost and nobody can read uploads and backups any more | The server stops instead of making a new key, and every backup reminds of a separate copy (`AMissingKeyFile_IsNotReplacedWhenThereAreEncryptedData`). Without a copy the data are gone: the price of encryption | Accepted | – |
| T-55 | D6/D, F12/D | A2 | Many requests fill the disk with log lines | A new file after 20 MB, files deleted after 30 days, alert when the disk is nearly full (`FilesOlderThanTheRetention_AreDeleted_AndOthersAreLeftAlone`); the number of files a day is not limited | Partial | SR-08 |

| Status | Threats |
|---|---|
| Mitigated | 32 |
| Partial | 13 |
| Open | 2 |
| Accepted | 8 |
| **Total** | **55** |

T-09, T-10, T-36 and T-47 were also checked on a running server with a throwaway database: no security headers; any host name is answered; text of a
deleted deck is still in the database file.

## 6. Coverage

Every pair of element and category that applies was considered: 88 pairs, 70 with at least one threat. Numbers are threat ids; "–" is
explained below, "·" does not apply to the type.

| Element | S | T | R | I | D | E |
|---|---|---|---|---|---|---|
| E1 | 01, 02, 48 | · | 03 | · | · | · |
| E2 | 01, 48 | · | 04 | · | · | · |
| E3 | 05 | · | 05 | · | · | · |
| E4 | 06 | · | 07 | · | · | · |
| E5 | 08 | · | – | · | · | · |
| P1 | 02 | 09, 10 | – | 11 | – | 09, 12 |
| P2 | 13, 14, 48 | 15, 16 | 17 | 18, 19, 20, 21, 22 | 23, 24, 25, 50 | 26, 51 |
| P3 | – | 28 | – | 28 | 27 | 28 |
| P4 | 29 | 30 | 31 | 32 | 33 | – |

| Element | S | T | R | I | D | E |
|---|---|---|---|---|---|---|
| D1 | · | 05 | · | 34, 35, 36, 49 | 37 | · |
| D2 | · | 38 | · | 34, 52, 39 | 40 | · |
| D3 | · | 41 | · | 52, 36, 49 | 42 | · |
| D4 | · | 05 | · | 43, 53 | 54 | · |
| D5 | · | 44 | · | 43 | – | · |
| D6 | · | 05 | · | 22 | 55 | · |
| F1 | · | 16 | · | – | – | · |
| F2 | · | – | · | – | – | · |
| F3 | · | 45, 46, 47 | · | 45 | 23 | · |
| F4 | · | – | · | 28 | 27 | · |
| F5 | · | 29 | · | 29, 32 | 33 | · |
| F6 | · | 05 | · | 34 | 37 | · |
| F7 | · | 38 | · | 34 | 40 | · |
| F8 | · | 05 | · | 43, 53 | – | · |
| F9 | · | 41 | · | 52 | 42 | · |
| F10 | · | 44 | · | – | – | · |
| F11 | · | 08 | · | – | – | · |
| F12 | · | 05 | · | 22 | 55 | · |

| Pair | Why no significant threat |
|---|---|
| E5/R | packages and their versions are public |
| P1/R | actions count only when the server has accepted them |
| P1/D | affects only the person's own page |
| P3/S | started only by the server, no address to connect to |
| P3/R | acts only on request of the server, which records the result |
| P4/E | its answer is read as data and never executed |
| D5/D | every clone holds the whole history |
| F1/I | between a person and their own screen |
| F1/D | affects only the person's own browser |
| F2/T | same page as F1; requests are covered by F3 |
| F2/I | between a person and their own screen |
| F2/D | affects only the person's own browser |
| F4/T | pipe between a process and its child |
| F8/D | the server does not start without valid settings and says why |
| F10/I | encrypted by SSH |
| F10/D | work continues locally and is sent later |
| F11/I | public packages, no data of users |
| F11/D | needed only for building; the running system works offline |

## 7. Security requirements

They come from the partial and open threats and, for SR-16, from the privacy policy. Those marked **done** are
described in [access control](ACCESS_CONTROL.md), [cryptography](CRYPTOGRAPHY.md) and
[logging and recovery](LOGGING_AND_RECOVERY.md).

| ID | Priority | Requirement | Threats | Verification | State |
|---|---|---|---|---|---|
| SR-01 | High | Offer a second factor (one-time code) for sign-in and require it for administrators | T-01 | test: a password alone does not open the administration | **done** |
| SR-02 | High | Let a user change the password (this ends other sessions) and refuse frequently used passwords | T-01 | tests of both rules | **done** |
| SR-03 | Low | Record sharing, joining, leaving, removing members and export in the audit log | T-03 | test per action | planned |
| SR-04 | Critical | Turn on two-factor sign-in of the GitHub account; merge into `main` only a pull request with passed checks | T-06, T-44 | GitHub settings; repository history | planned |
| SR-05 | Medium | In CI: lock file for NuGet, actions fixed by commit hash, search for vulnerable packages and for secrets | T-08, T-43 | the CI run fails on a planted example | planned |
| SR-06 | High | Send Content-Security-Policy, `frame-ancestors 'none'`, `nosniff` and Referrer-Policy; answer only to configured host names | T-09, T-10, T-47 | test of the headers and of a foreign host name | planned |
| SR-07 | High | Write structured security events (sign-in failures, refused access, token reuse) without emails, names or texts | T-17, T-22 | test of events and of their content | **done** |
| SR-08 | Medium | Limit requests per account as well as per address, trust the address sent by the local web server, and stop uploads when little disk space is left | T-23, T-24, T-40, T-55 | test with two users behind one proxy | planned |
| SR-09 | Medium | Run the document reader without access to the database and the upload folder | T-28 | a test reader that tries to open the database fails | planned |
| SR-10 | High | Create the database, the upload folder and copies with rights for the owner only (0600 / 0700) | T-34 | test of the rights | **done** |
| SR-11 | High | Define what is encrypted, with which key and where the key is kept; encrypt backups | T-52 | a backup cannot be read without the key | **done** |
| SR-12 | Medium | Delete old copies after a set time and overwrite deleted data in the database file | T-36 | test: deleted text is not found in the file | planned |
| SR-13 | High | Protect every uploaded file and every backup with a checksum that needs a key; check it before use | T-38, T-41 | test with a changed byte | **done** |
| SR-14 | High | Make backups by a script on a schedule and prove the restore by a drill | T-42 | record of the drill | **done** |
| SR-15 | Medium | Refuse to start on an outside address without HTTPS unless the operator confirms a proxy | T-45 | test of the start | planned |
| SR-16 | Medium | Let a user delete their account with all content and download their data | Privacy policy, 7 | test: nothing of the account is left except numbers without a person | planned |

## 8. Keeping the model up to date

The model is reviewed when an element, a flow or a trust boundary is added, when the server is to be opened to a network or the paid service
is to be used, and after every security incident. When a requirement is implemented, the status of its threats changes in the same pull request.

| Version | Change |
|---|---|
| 1.0 | first model, 47 threats |
| 1.1 | two-factor sign-in and password change: T-01 mitigated, T-48 to T-51 added, SR-01 and SR-02 done |
| 1.2 | encryption, backups, rights of files: T-34, T-38, T-41 mitigated, T-35 divided (T-52), T-53 and T-54 added, SR-10, SR-11 and SR-13 done |
| 1.3 | log files added (D6, F12); T-17, T-22 and T-42 mitigated, T-24 partial, T-55 added, SR-07 and SR-14 done |
| 1.4 | the repository is public: T-44 described anew, status unchanged |
