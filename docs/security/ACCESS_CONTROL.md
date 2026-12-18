# Identification, authentication and access control

Version 1.0, 2026-12-18. Decisions and their reasons; the rules are in the [security policy](SECURITY_POLICY.md#7-secure-implementation).

## 1. Identification

| Identifier | Used for | Properties |
|---|---|---|
| Email | signing in, searching accounts as an administrator | unique without regard to case; shown only to its owner and to administrators |
| Account id (random GUID) | tokens, ownership of data, audit log | never changes, says nothing about the person |
| Display name | shown to members of a group | not unique and never used to recognise somebody |
| Group code (8 random characters) | joining a group | secret of the group, not of a person; can be replaced |

A wrong email and a wrong password give the same answer after the same time, so signing in does not reveal who has an account.

## 2. Authentication

| Method | Students | Administrators | When |
|---|---|---|---|
| Password | required | required | every sign-in, and again before password or second factor are changed |
| One-time code from an app (TOTP) | optional | **required** for the administration | after the password |
| Recovery code | with TOTP | with TOTP | instead of the app, once per code |
| Refresh token in a cookie | automatic | automatic | continues a session for up to 7 days |

**Why these.** A password works without any device. TOTP needs neither the internet nor an outside service, which fits an application that works
offline; codes by email or SMS would need both. Administrators can block people, so one stolen password must not be enough. For students the
second factor stays a choice: a lost phone must not cost somebody their exam preparation. Biometrics and hardware keys (WebAuthn) are left for
later; they need HTTPS outside `localhost`.

| Secret | Stored as | Reason |
|---|---|---|
| Password | PBKDF2 with HMAC-SHA512, 220 000 rounds (recommended by OWASP), own salt; ASP.NET Core Identity | slow on purpose; no 72-byte limit as in bcrypt, so a long password counts completely |
| TOTP secret | encrypted with ASP.NET Core Data Protection; the keys are outside the database | it must be readable to compute codes, so it cannot be a hash |
| Recovery codes, refresh tokens | SHA-256 | random values of about 49 and 256 bits cannot be guessed from a dictionary, so a fast hash is enough |

**Rules**

- Password: 8–128 characters, a letter and a digit, not on the list of frequent passwords, at least 8 characters besides the name in the email.
- TOTP: RFC 6238, 6 digits, 30 seconds, one step of tolerance. Every code works once.
- Five wrong passwords *or codes* lock the account for 15 minutes. With a second factor the right password does not clear the count; otherwise
  somebody who knows the password could try codes without end.
- The right password alone gives only a challenge that is valid for 5 minutes and opens nothing.
- Turning the second factor on or off and changing the password end all other sessions.
- The second factor starts to count only after a first right code, so a failed set-up locks nobody out.

**Losing a factor**

| Lost | Way back |
|---|---|
| Phone | recovery code, then set the app up again |
| Phone and recovery codes | an administrator resets the second factor; the password is still needed, the action is in the audit log |
| An administrator's phone and codes | another administrator resets it; keep two administrators |
| Password | no way back in this version |
| Data protection keys (database moved to another computer) | recovery codes still work; copy the keys together with a backup |

## 3. Access control

**Model: roles combined with ownership (RBAC + DAC).**

| Question | Decided by | Example |
|---|---|---|
| What kind of functions? | role: `Student` or `Admin` (RBAC) | only an administrator opens the audit log |
| Whose data? | owner of the object | a deck is visible to its owner; for everybody else it does not exist (404) |
| Who else may see it? | the owner shares it with a group (DAC) | members read accepted cards of a shared deck |
| Under which condition? | state of the session | administration needs a session with a second factor |

**Why not another model.** Roles alone cannot tell two students apart, and all content is personal. Mandatory levels do not fit, because there is
no hierarchy of secrecy among students. A full attribute-based model would need a rule engine for what a few fixed conditions express.

| Right | Visitor | Student | Group member | Group owner | Administrator |
|---|:-:|:-:|:-:|:-:|:-:|
| Register, sign in | ✓ | | | | |
| Own decks, cards, materials, reviews, quizzes, statistics | | ✓ | ✓ | ✓ | ✓ (own) |
| Read and copy decks shared with the group | | | ✓ | ✓ | |
| Share an own deck with the group | | | ✓ | ✓ | |
| Rename the group, replace its code, remove members | | | | ✓ | |
| Accounts: list, block, AI limit, reset second factor | | | | | ✓ with 2 factors |
| Usage and audit log | | | | | ✓ with 2 factors |
| Decks, cards and results of other people | | | | | |

**Least privilege.** Nobody can change a role in the application. Administrators cannot read learning content, block themselves or reset their own
second factor. The check is made on the server directly before the operation; hidden buttons are only a convenience.

## 4. Where it is in the code

| Part | Place |
|---|---|
| Codes and recovery codes | `Domain/Users/Totp.cs`, `RecoveryCode.cs`, `TwoFactorAuth.cs` |
| Signing in, changing factors | `Application/Auth/AuthService.cs`, `SecondFactorVerifier.cs`, `AccountSecurityService.cs` |
| Password rules, lock | `Infrastructure/Identity/CommonPasswordValidator.cs`, `UserAccountStore.cs` |
| Tokens, challenge, policy for the administration | `Api/Auth/` |
| Tests | `TwoFactorTests` (domain and API), `AuthServiceTests`, `AdminAccessTests`, `EveryEndpointTests`, `DataIsolationTests` |

Setting: `TwoFactor:RequiredForAdmins` (default `true`). Only the demonstration, whose passwords are public, switches it off.
