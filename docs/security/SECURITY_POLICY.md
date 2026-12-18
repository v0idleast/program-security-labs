# Security policy

Version 1.4, 2026-12-18. Owner: Vladyslav Yampol. Internal document of the project.

## 1. Purpose

The policy sets the rules that keep StudyForge and the data in it safe while it is developed, operated and changed. It protects:

- **confidentiality** of lecture texts, cards, emails, password hashes and secrets;
- **integrity** of accounts, learning history, the audit log and the source code;
- **availability** of the application on the computer where it runs, also without the internet;
- **accountability** for administrative and destructive actions.

Every rule has an identifier and a way to check it. A rule marked **→ SR-…** is not fulfilled yet; the requirement with that number in the
[threat model](THREAT_MODEL.md#7-security-requirements) says what is missing.

## 2. Scope

| Covered | Not covered |
|---|---|
| Source code, tests, scripts and documents of this repository | Inside of GitHub, NuGet, npm and Ollama |
| Server, web client, document reader, use of the local model | Operating system and browser |
| Database, uploaded files, backups, configuration, secrets | Public hosting: StudyForge is made for one computer |
| Development computer, GitHub repository, GitHub Actions | Demonstration data with invented accounts |

## 3. Roles and responsibilities

| Role | Responsibility |
|---|---|
| Policy owner (developer) | Keeps the policy and the threat model correct, decides on exceptions, repairs vulnerabilities |
| Reviewer | Checks security changes when one is appointed; otherwise the owner re-reads the whole change after a break |
| Operator | Protects the computer, the configuration and the backups; installs updates |
| Administrator | Blocks accounts, sets limits, reads the audit log; has no access to learning content |
| Student | Keeps the password secret and uploads only material they may use |

In a small installation one person can be developer, operator and administrator at the same time.

## 4. Security principles

| ID | Principle | In StudyForge |
|---|---|---|
| P-1 | Closed by default | Every request needs a signed-in user unless it is marked as open; only sign-in, registration, session renewal, sign-out and the health check are |
| P-2 | Least privilege | Two roles; an administrator manages accounts but cannot read content |
| P-3 | Several layers | For example: file type check, then a separate reading process, then limits of time and memory |
| P-4 | Safe default settings | The server listens on this computer only, the paid service is off, no default administrator exists |
| P-5 | Outside content is data | Files, imported decks, lecture text and the model's answers are never trusted or executed |
| P-6 | Few data, few parts | Nothing is collected "for later"; the paid service and API description are off unless needed |
| P-7 | No secrets in code | Secrets come only from the environment |

## 5. Secure development environment

| ID | Rule | How it is checked |
|---|---|---|
| SEC-5.1 | Every device has its own SSH key for GitHub; the private key never leaves it | list of keys in GitHub |
| SEC-5.2 | The GitHub account uses two-factor sign-in | GitHub settings **→ SR-04** |
| SEC-5.3 | Changes reach `main` through a pull request with passed checks (project policy V-1, V-2) | repository history **→ SR-04** |
| SEC-5.4 | Secrets, databases, uploads and real personal data are never committed | `.gitignore`, reading the diff **→ SR-05** |
| SEC-5.5 | Versions of packages are fixed; a new package needs a reason, a known source and a suitable licence | `Directory.Packages.props`, `package-lock.json`, review |
| SEC-5.6 | Tests use invented data and never call a paid service or a real model | review; CI has no keys |
| SEC-5.7 | An AI assistant gets no secrets and no real users' data; its code is read and tested like any other | review |

## 6. Software protection

| ID | Rule | How it is checked |
|---|---|---|
| SEC-6.1 | The repository is public for reading; only named people may write to it, and nothing secret is committed (project policy V-5) | GitHub settings, review of the diff |
| SEC-6.2 | Published history is not rewritten (project policy V-4) | repository history |
| SEC-6.3 | The signing key has at least 32 random bytes; outside development the server does not start without it | start of the server |
| SEC-6.4 | A key or password that may have been seen by others is replaced the same day | record of the incident |
| SEC-6.5 | Before every change of the database structure a copy is made and restored after a failure | `MigrationTests` |
| SEC-6.6 | Data files and backups can be read only by the operator's computer account | `NewFiles_AreForTheirOwnerOnly` |
| SEC-6.7 | Uploaded files and backups are encrypted and checked before use | `EncryptionTests`, `BackupTests` |
| SEC-6.8 | The disk of the computer that runs StudyForge is encrypted | operator (FileVault, LUKS, BitLocker) |
| SEC-6.9 | A copy of the key file is kept apart from the backups; the master key is replaced yearly and after any suspicion | operator's record |

## 7. Secure implementation

### 7.1 Input

| ID | Rule | How it is checked |
|---|---|---|
| SEC-7.1 | All input is validated on the server; the checks in the browser are only for convenience | tests of invalid input for each endpoint |
| SEC-7.2 | The type of a file is recognised by its content; size, storage and length of text are limited | `DocumentServiceTests` |
| SEC-7.3 | PDF and Word files are never opened inside the server process | `HostileDocumentsTests` |
| SEC-7.4 | Names of stored files are made by the server; names given by users are only shown | `LocalFileStorageTests` |
| SEC-7.5 | The database is queried through EF Core; SQL text is never built from input | review |
| SEC-7.6 | User text is inserted into pages only as text, never as HTML | review, search for `dangerouslySetInnerHTML` **→ SR-06** |

### 7.2 Authentication and sessions

| ID | Rule | How it is checked |
|---|---|---|
| SEC-7.7 | Passwords have 8–128 characters with a letter and a digit, are not on the list of frequent passwords and are stored only as salted slow hashes | `AuthEndpointsTests`, `TwoFactorTests` |
| SEC-7.8 | Five wrong passwords or codes lock an account for 15 minutes; sign-in and registration are limited to 10 a minute per address | `AuthEndpointsTests` **→ SR-08** |
| SEC-7.9 | An access token lives 15 minutes and stays in memory; a refresh token is single-use, stored as a hash and sent only in an HttpOnly, SameSite=Strict cookie | `AuthEndpointsTests`, `AuthServiceTests` |
| SEC-7.10 | Blocking an account ends its sessions at once | `Blocking_EndsEverySessionAtOnce` |
| SEC-7.11 | The administration opens only for a session with a second factor; students may turn it on | `TheAdministration_OpensOnlyAfterASecondFactor` |
| SEC-7.24 | Password and second factor are changed only after the password was typed again; the change ends all other sessions | `TwoFactorTests` |
| SEC-7.25 | Secrets that must be readable are stored encrypted, with the key outside the database | `TurningItOn_EndsOtherSessions_AndStoresNothingReadable` |

### 7.3 Access control

| ID | Rule | How it is checked |
|---|---|---|
| SEC-7.12 | Every query is limited to the current user; a foreign identifier is answered like a missing one (404) | `EveryEndpointTests`, `DataIsolationTests` |
| SEC-7.13 | A new endpoint is closed to visitors and gets a test of refused access | `EveryEndpointTests` fails for an unprotected endpoint |
| SEC-7.14 | Roles are not changed in the application; the first administrator comes from the environment | `AdminAccessTests` |

### 7.4 Cryptography

| ID | Rule | How it is checked |
|---|---|---|
| SEC-7.15 | Only standard algorithms from .NET libraries are used; own algorithms are forbidden. Encryption is always authenticated | review, `EveryChangedByte_IsNoticed` |
| SEC-7.16 | Random values for tokens, codes and keys come from the cryptographic generator | review, search for `new Random` |
| SEC-7.17 | Outside one computer StudyForge works only behind HTTPS | **→ SR-15** |

### 7.5 Errors, logs and audit

| ID | Rule | How it is checked |
|---|---|---|
| SEC-7.18 | An unexpected error gives the user an identifier, not details | review of `GlobalExceptionHandler` |
| SEC-7.19 | Passwords, tokens, lecture and card texts, file names and emails are not written to logs | `NoSecretsOrContent_GetIntoTheFiles`, `SignIns_AreAudited_ButNotTypedTexts` |
| SEC-7.20 | Sign-in, deletion and administrative changes are written to the audit log in the same transaction as the change | `AuditTests` **→ SR-03** |
| SEC-7.26 | Every request is logged with time, user, address, result and an id that the user also sees | `LoggingTests` |

### 7.6 Model and external services

| ID | Rule | How it is checked |
|---|---|---|
| SEC-7.21 | The model server must be on this computer and the model on the approved list | `AiSettingsTests` |
| SEC-7.22 | Every answer of the model is validated and its cards stay drafts until a person accepts them | `CardAnswerParserTests`, `CardLifecycleTests` |
| SEC-7.23 | The paid service is never a default or a fallback; it needs a setting, a switch and a key | `AiSettingsValidator`, review |

## 8. Security verification

| Check | When | Result needed |
|---|---|---|
| Build without warnings, linter, all tests (CI) | every pull request | passed |
| Reading the whole diff with this policy in hand | every pull request | no rule broken |
| `dotnet list package --vulnerable --include-transitive`, `npm audit` | before a release and monthly **→ SR-05** | no known vulnerability of high or critical severity |
| Review of the threat model | when an element or data flow changes | statuses are correct |
| Restore of a backup | every six months and after a change of the procedure | data complete |
| `--monitor` | every 15 minutes on an installation that others use | no alert |

A version is released only when all checks have passed and no open vulnerability of level S1 or S2 is known.

## 9. Vulnerability management

1. **Report.** A vulnerability is recorded as a private GitHub issue with the version, steps and effect. Passwords, tokens and users' texts are
   not put into it.
2. **Assess** within three days:

| Level | Meaning | Repaired within |
|---|---|---|
| S1 Critical | Access to other people's data or code execution without an account | 2 days; the server is stopped until then |
| S2 High | The same with an ordinary account, or loss of data | 7 days |
| S3 Medium | Limited effect or rare conditions | 30 days |
| S4 Low | Weakness without a direct effect | next planned version |

3. **Repair** together with a test that fails without the repair.
4. **Check again**: the steps of the report no longer work; the threat model is updated.
5. **Inform** the operator what to install; inform users if their data were affected.

## 10. Privacy

Rules for personal data are a separate document that can be shown to users: the [privacy policy](PRIVACY_POLICY.md).

## 11. Exceptions

An exception names the rule, the reason, the risk, a substitute measure and an end date, and is approved by the policy owner.

| Rule | Reason | Substitute | Until |
|---|---|---|---|
| SEC-5.3 | Protection of `main` is available since the repository became public, but is not turned on yet | pull requests by agreement, CI on each of them | protection is turned on, review 2027-06-18 |

Rules marked **→ SR-…** are planned work, not exceptions; their order is given by the priority of the requirement.

## 12. Related documents

[Threat model](THREAT_MODEL.md) · [Access control](ACCESS_CONTROL.md) · [Cryptography](CRYPTOGRAPHY.md) · [Logging and recovery](LOGGING_AND_RECOVERY.md) · [Privacy policy](PRIVACY_POLICY.md) · [Project policy](../project/PROJECT_POLICY.md) ·
[Architecture](../architecture.md#security-boundaries-and-data-isolation) ·
[Security-sensitive configuration](../manuals/system-programmer-manual.md#10-security-sensitive-configuration) ·
[Hardening report](../hardening-report.md)

The order of sections 5, 6, 7–8 and 9 follows the four groups of NIST SP 800-218: prepare the organization, protect the software, produce
well-secured software, respond to vulnerabilities.

## 13. Final provisions

The policy is in force from the date of its merge into `main`. It is reviewed every six months, after an S1 or S2 vulnerability and when the
threat model changes. Changes are made by pull request with a reason. If it contradicts another document on a question of security, this
policy applies.
