# Integrity and distribution

Version 1.0, 2026-12-18. What is protected against unnoticed changes, how the application is distributed, and what protects that model.

## 1. Data the user can influence

| Data | Control | Effect of a change |
|---|---|---|
| Access token | HMAC-SHA256, one allowed algorithm, issuer and audience checked | refused (401) |
| Ids of decks, cards and documents | owner checked on the server | object of somebody else does not exist (404) |
| Input and uploaded files | validation, type and size limits, reading in an isolated process | refused, or the reading fails |
| Group code | checked on the server, limited attempts | no membership |

## 2. Artifacts kept by the server

| Artifact | Control | Type |
|---|---|---|
| Uploaded files | AES-256-GCM, bound to the stored file name | authenticated encryption |
| Secrets of authenticator apps | AES-256-GCM, bound to the account | authenticated encryption |
| Backups | AES-256-GCM, encrypted table of contents with SHA-256 of every file | authenticated encryption and hash |
| Source code | Git history, tests for pull requests and `main` | process |

A changed file or backup is refused, not repaired. Details: [cryptography](CRYPTOGRAPHY.md), [recovery](LOGGING_AND_RECOVERY.md).

**Not covered:** the database file itself is not authenticated; it relies on the rights of the operator's account. Releases are not signed,
because the application is run from its source code.

## 3. Distribution model

StudyForge is free and **self-hosted**: the operator runs it from source, students use it in the browser. There is no paid version, so there
is no licence key or copy protection. Without a licence file the usual copyright rules apply.

| Threat to the model | Protection |
|---|---|
| Use beyond the rights of the account | roles, ownership, second factor for the administration |
| Excessive use of the AI model | daily limit per user, one active job |
| Taking study data of somebody else | ownership on the server, sharing only by the owner |
| Changed browser client | the server checks every request again |

**Rule:** no secret and no final decision is placed in the browser. Obfuscation only makes analysis slower, so it is not counted as protection.

**If finished builds are distributed later,** each release gets a digital signature. The public key is published; the private key stays with the
developer.
