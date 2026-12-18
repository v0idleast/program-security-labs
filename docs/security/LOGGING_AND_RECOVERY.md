# Logging, monitoring and recovery

Version 1.0, 2026-12-18.

## 1. Log

One JSON object per line in `logs/studyforge-<day>-<number>.jsonl` (setting `FileLog:Folder`). The console shows the same for people.

| Field | Content |
|---|---|
| `time`, `level`, `component`, `event`, `message` | in every line; time in UTC with milliseconds |
| `requestId`, `ip`, `userId` | in every line written during a request; the id is also in the answer header `X-Request-Id` and in error messages |
| others | depend on the event, for example `status`, `durationMs`, `action`, `outcome`, `targetId` |

| Level | Used for |
|---|---|
| Debug | health checks; not written by default |
| Information | finished requests, successful audited actions, backups |
| Warning | refused requests (401, 403, 429), refused sign-ins, copied tokens, backups switched off |
| Error | answers 5xx, unhandled exceptions, failed backups, damaged files |

| Event | When |
|---|---|
| `http.request` | every finished request: method, path, status, duration |
| `audit` | every saved entry of the audit log: sign-in, deletion, administration, password and second factor |
| `auth.unknown_email`, `auth.token_reuse` | refused sign-in without an account; a copied refresh token |
| `backup.made`, `backup.failed`, `backup.off` | automatic backups |
| `message` | everything else |

**Who, what, when, result.** The audit entry names the account, action, object and outcome; the request line with the same `requestId` adds address and
status. Audit entries are in the log too, because the log survives the loss of the database.

**Never logged:** passwords, tokens, codes, keys, emails, names, titles, lecture and card texts, file names, queries and bodies of requests. As a second
barrier a filter removes tokens, emails and fields with such names. Line breaks inside values are escaped, so nobody can forge a line.

**Keeping.** A new file every day and after 20 MB; files are deleted after 30 days; only the owner can read them.

## 2. Monitoring

`--monitor` looks at the last 15 minutes, prints alerts and ends with code 1 if there is one, so it can be started by cron or launchd.

| Indicator | Alert |
|---|---|
| Server | no answer, or health check failed |
| Refused sign-ins, all accounts | 10 |
| Refused or unsuccessful requests (401, 403, 404, 429) of one user or address | 30 |
| Copied refresh tokens | 1 |
| Answers 5xx | 3 |
| Exports by one user | 20 |
| Newest backup | older than the interval + 2 h, none, or switched off |
| Free space of the disk | less than 5 GB |
| Unreadable log lines | 1 |

The limits are meant for a few dozen users.

## 3. What is needed for recovery

| Needed | In the backup? |
|---|---|
| Database: accounts, cards, history, audit log | yes |
| Uploaded files | yes |
| Key file `master.key` | **no**: keep a copy in another place |
| Settings and `Jwt__SigningKey` | no: keep them with the key file; a new signing key only signs everybody out |

Not backed up, because it can be made again: the program (Git), packages, build output, AI models, demonstration data. Logs are not in the backup
either: they tell about a loss only if somebody copies them.

## 4. Backup strategy

| Question | Decision | Reason |
|---|---|---|
| Type | full | the data are small; a chain of partial copies would make a restore more fragile |
| How often | every 24 h while the server runs, made up for at the next start; by hand before updates | |
| Kept | the newest 7 and one for each of 4 earlier weeks | a mistake is often noticed only after days |
| Place | `Backup:Folder` on another disk, plus one copy a week outside the computer | three copies, two media, one elsewhere |
| Integrity | AES-256-GCM and an encrypted table of contents; every backup is read back at once | [cryptography](CRYPTOGRAPHY.md) |
| RPO | 24 h | one day of studying can be repeated |
| RTO | 30 min | stop, restore with one command, start, check |

Automatic backups are off until `Backup:Folder` is set; the log and `--monitor` remind of it.

## 5. Recovery

1. Stop the server. Copy the logs if the reason of the loss is not known.
2. Put the key file and the settings in their place and move what is left of the data away.
3. `--restore <file>`: everything is checked before the first byte is written. All sessions of the backup are ended, so that a session that was signed
   out or stolen later does not come back.
4. Start the server, run `--monitor`, sign in and open a deck.

After a suspected break-in also: replace the signing key and the master key, let the affected people change their passwords, read the log by `ip` and
`userId`, and repair the cause **before** the server is opened again.

**Drill of 2026-12-18** with demonstration data: all data deleted, restored from a backup and compared. All 24 tables had the same number of rows
except the sessions, which are ended on purpose; an uploaded text was complete; from the loss to a working server it took about a second. The drill
is repeated every six months and after a change of the procedure.
