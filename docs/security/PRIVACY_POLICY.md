# Privacy policy

Version 1.3, 2026-12-18. For everybody who has an account in a StudyForge installation.

## 1. In short

StudyForge runs on one computer. Your lecture texts, cards and results are stored there, are visible only to you unless you share a deck, and
are not sent to any outside service. There is no advertising, tracking or analytics.

## 2. Who is responsible

StudyForge is a program, not an online service. The **operator** – the person who runs it on their computer – decides who may use it and is
responsible for the data in it. Ask the operator your questions about your data.

## 3. What data are stored and why

| Data | Where they come from | Why they are needed |
|---|---|---|
| Email, display name, date of registration, role | you, at registration | to sign you in and to show your name in groups |
| Password, only as a salted hash | you | to check it; nobody can read the password itself |
| Two-factor sign-in, if you turn it on: encrypted key of your app, hashes of the recovery codes, when a code was last used | the server | to check your codes |
| Number of failed sign-ins, end of a lock, blocked or not | the server | to stop guessing of passwords |
| Sessions: hash of a random token, times of creation and end | the server | to keep you signed in |
| Uploaded files, pasted texts and the sections made from them | you | to make cards and show their source |
| Decks, cards, tags, explanations | you, the model or the rules | the learning itself |
| Answers: grade, time used, date; schedule of each card | your reviews | to plan the next repetition and show statistics |
| Quizzes with your answers and results | you | to grade them and show the history |
| Groups: name, members, shared decks, join date | you and other members | to learn together |
| Card generations: model, number of cards and tokens, times, reason of a failure | the server | limits and information about problems |
| Server log: time, your account number, network address, address of the page and result of each request | the server | to find faults and attacks |
| Audit log: who, which action, on what, when, result – only identifiers, no texts | the server | to clear up misuse and mistakes |

**Not collected:** real name, date of birth, phone number, location, payment data, device fingerprint. Your browser's time zone is sent with a request to count days correctly and is
not stored.

Please do not upload texts with personal data of other people. The program cannot recognise them and stores the text as it is.

## 4. What is kept in your browser

- one cookie, `sf_refresh`, that keeps you signed in: only for this, not readable by scripts, valid for 7 days after it was last renewed;
- the chosen theme and the messages you closed.

## 5. Who can see what

| Person | Sees |
|---|---|
| You | all your content |
| Members of your group | your display name, the date you joined, the number of your reviews this week, your streak, and accepted cards of decks you shared |
| Administrator | your name, email, date of registration, state of the account, number of generated cards and the audit log; **not** your decks, cards, texts or results |
| Operator | technically everything, because the files are on their computer; uploaded files and backups are encrypted, but the operator holds the key |

## 6. Transfer to others

Nothing is transferred. Cards are drafted by a model on the same computer, and the program refuses a model server anywhere else.

The operator can deliberately switch on a paid cloud service (Anthropic Claude). Then the passages from which you make cards would be sent
to that company. It is off by default, and the operator must tell all users before switching it on.

Decks you export, and copies that other members made of your shared decks, are outside your control afterwards.

## 7. How long data are kept, and deleting

| Data | Kept |
|---|---|
| Account and content | until you delete the content, or the installation is removed |
| A deleted deck, card or material | its text leaves the application at once; numbers without text (dates, grades, scores) stay in your statistics |
| Sessions | deleted by a daily job 30 days after they expire |
| Audit log | 365 days; the operator can change this, but not below 30 |
| Server log | 30 days |
| Copies of the database (backups, copies before updates) | automatic backups up to about five weeks, others until the operator deletes them |

**Two limits you should know:**

1. *Deleted text can remain for some time* in older copies and in unused parts of the database file. It is not shown anywhere, but somebody with
   the files could find it. Planned improvement: SR-12 of the threat model.
2. *An account cannot be deleted in the application yet*. You can delete all your decks, materials and groups yourself. Planned
   improvement: SR-16.

## 8. How data are protected

Salted password hashes, lock after repeated failures, short sessions that can be ended at once, strict separation of users, checks of uploaded
files, no texts in logs, encrypted uploads and backups, files closed to other accounts of the computer. The operator keeps the computer and the backups safe. Details are in the internal security documents.

## 9. Your choices

You can turn on two-factor sign-in and change your password under **Account**. You can see and correct your content, export decks as JSON or CSV, stop sharing, leave a group, and delete content at any time. Your
name and email cannot be changed in this version. If you think that somebody used your account, change the password at once (this signs out all other devices)
and tell the administrator.

## 10. Changes

The date and version are at the top. The operator tells users about a change before it takes effect if more data are collected, data are given
to somebody else, or they are kept longer.
