# Cryptographic strategy

Version 1.0, 2026-12-18. What is encrypted, when, with which key, and how keys are replaced.

## 1. Rules

1. Only algorithms from the .NET library are used; nothing is invented or implemented by hand.
2. Data are encrypted only with **authenticated** encryption (AES-256-GCM). Modes without a check of integrity (ECB, CBC, CTR alone) and old algorithms
   (DES, 3DES, RC4, MD5, SHA-1 as a hash) are forbidden. The one use of SHA-1 is HMAC-SHA1 inside TOTP, which the standard and the apps require.
3. Nothing is used before its tag was checked. A failed check is an error for the user and an entry in the log, never a warning.
4. Every purpose has its own key. Keys come from the cryptographic random generator and are never in the code, the repository, the database or the log.

## 2. Data and their protection

| Data | Needed | Protection |
|---|---|---|
| Passwords | nobody can read them | PBKDF2-HMAC-SHA512, 220 000 rounds, own salt |
| Refresh tokens, recovery codes | nobody can read them | SHA-256 of a random value |
| Secrets of authenticator apps | confidentiality, integrity | AES-256-GCM, bound to the account |
| Uploaded files | confidentiality, integrity | AES-256-GCM, bound to the name of the stored file |
| Backups | confidentiality, integrity, completeness | AES-256-GCM; encrypted table of contents with SHA-256 of every file |
| Access token, sign-in challenge | integrity, authenticity | HMAC-SHA256, different audience |
| Database with cards, extracted text, emails | confidentiality | rights for the owner only (0600) and **disk encryption of the computer** |
| Browser ↔ server on one computer | – | does not leave the computer; over a network HTTPS is required |
| Display names, settings, statistics | – | protected as part of the database |

**Why the database itself is not encrypted.** SQLite has no encryption of its own; it would need a replaced native library. The server would also have to
hold the key on the same computer all the time, so the gain over disk encryption would be small. The remaining risk is accepted as T-35 in the
[threat model](THREAT_MODEL.md): the text extracted from an uploaded file can be read by whoever can read the database.

## 3. When data are encrypted and decrypted

| Data | Encrypted | Decrypted |
|---|---|---|
| Uploaded file | in memory, before the first byte reaches the disk | in memory, when its text is extracted |
| Authenticator secret | when the set-up starts | in memory, to check one code |
| Backup | while it is written; then it is read back and checked | at a restore, completely checked before anything is written |

Format of everything encrypted: `SFE1` · key version (4 bytes) · nonce (12) · encrypted data · tag (16). The nonce is random and new every time. The tag also
covers the header and the **context** (name of the file, account, or id of the backup), so a valid piece cannot be put in the place of another one.

## 4. Keys

| Key | Place | Made | Replaced |
|---|---|---|---|
| Master key, 256 bits | file `~/.studyforge/master.key` (setting `Encryption:KeyFile`), rights 0600; the server refuses a file that others can read | at the first start | yearly, or at once if somebody may have seen it: `--rotate-key` |
| Keys for uploads, authenticator secrets, backups | nowhere; derived from the master key with HKDF-SHA256 and the texts `studyforge/upload/v1`, `…/two-factor/v1`, `…/backup/v1` | when needed | with the master key |
| Signing key of tokens, at least 256 bits | environment variable `Jwt__SigningKey` | by the operator | yearly or at once; everybody signs in again |

**Rotation** adds a new version to the key file and encrypts uploads and authenticator secrets again. Old versions stay in the file only to read old
backups; a version is removed by hand when the last backup made with it is deleted. An interrupted rotation loses nothing and can be repeated.

**Copy of the key file.** Without the key file uploads and backups cannot be read by anybody. Keep a copy, but not where the backups are: whoever has both
can read everything. If the file is missing while there are encrypted files, the server does not start instead of silently making a new key.

## 5. Commands

Run in place of the server, with the same settings (`dotnet run --project src/StudyForge.Api -- <command>` or `dotnet StudyForge.Api.dll <command>`):

| Command | Does |
|---|---|
| `--backup <folder>` | makes and checks an encrypted backup; the server may go on running |
| `--verify-backup <file>` | checks a backup completely, writes nothing |
| `--restore <file>` | checks, then restores into an empty place; never overwrites data; ends all sessions |
| `--encrypt-uploads` | once after an update from a version that stored uploads in clear |
| `--rotate-key` | new master key |

## 6. Where it is in the code

`Infrastructure/Encryption` (`MasterKeyRing`, `DataCipher`, `KeyRotation`, `FilePermissions`), `Infrastructure/Storage/EncryptedFileStorage.cs`,
`Infrastructure/Backup/BackupService.cs`; tests `EncryptionTests`, `BackupTests`, `TwoFactorTests`.

**Known limits.** A backup is made in memory, so the database must be smaller than 2 GB. Copies that the server makes before a change of the database
structure are not encrypted; they lie beside the database with the same rights. Deleted text can remain in the database file (SR-12).
