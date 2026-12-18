# Software requirements specification

Version 1.0, 2026-12-18. The structure follows ISO/IEC/IEEE 29148:2018 in a shortened form.

## 1. Introduction

**Purpose.** To state what StudyForge must do and how each requirement is verified.
**Scope.** A local web application that drafts flashcards from lecture material, lets the student check them and schedules their study.

| Term | Meaning |
|---|---|
| Deck | Cards on one subject that belong to one student |
| Draft | A generated card that nobody has accepted yet |
| Material | An uploaded file or pasted text |
| Section | A part of a material under one heading |
| Review | One attempt to recall a card, graded by the student |

## 2. Users and needs

| User | Need |
|---|---|
| Student | Prepare cards quickly, know what to repeat today, see progress |
| Group owner, group member | Share decks without giving access to private data |
| Administrator | Manage accounts, limits and the audit log without seeing students' content |

## 3. Environment and constraints

- One computer with macOS or Linux; .NET 10, Node.js 24; a current Chrome, Safari or Firefox.
- C-1: no paid service is required. C-2: no internet connection is required after installation.
- C-3: lecture text does not leave the computer in the default configuration.
- Assumption: the computer and its user account are controlled by the person who installed the system.

## 4. Functional requirements

Priority: M – must, S – should. Verification: T – automated test, D – demonstration.

| ID | The system shall | Priority | Verification |
|---|---|---|---|
| FR-1 | register and sign in users with the roles Student and Admin | M | T |
| FR-2 | let a student create, edit, archive and delete decks | M | T |
| FR-3 | accept PDF, DOCX, TXT and Markdown files up to 10 MB, or pasted text | M | T |
| FR-4 | extract the text and split it into sections, or say why a file cannot be read | M | T, D |
| FR-5 | draft basic, cloze and multiple-choice cards with a local language model | M | T, D |
| FR-6 | draft cards by fixed rules when the model cannot be used, and show the reason | M | T, D |
| FR-7 | keep generated cards as drafts until the student accepts, edits or rejects them | M | T |
| FR-8 | let a student write and edit cards by hand | M | T |
| FR-9 | schedule accepted cards by spaced repetition | M | T |
| FR-10 | run quizzes and grade them by fixed rules | M | T |
| FR-11 | show learning statistics | M | T |
| FR-12 | let students form groups, share decks read-only and copy them | S | T |
| FR-13 | show a weekly leaderboard of a group | S | T |
| FR-14 | export and import decks in JSON and CSV, listing all problems before saving | S | T |
| FR-15 | let an administrator block accounts and set AI limits | M | T |
| FR-16 | record significant actions in an audit log | M | T |

## 5. Quality requirements

| ID | Requirement | Verification |
|---|---|---|
| NFR-1 | 20 cards from a typical English text within 3 minutes, Ukrainian within 5, on an Apple M4 with 16 GB | measurement |
| NFR-2 | The review queue answers within 300 ms | measurement |
| NFR-3 | A user never receives another user's private data; a foreign identifier is answered like a missing one | T |
| NFR-4 | Passwords are stored only as salted hashes, refresh tokens only as hashes | T, inspection |
| NFR-5 | A restart loses no finished work and creates no duplicate cards | T |
| NFR-6 | The interface works from 375 px wide screens and with the keyboard | D |
| NFR-7 | At least 80 % of the domain layer is covered by tests | coverage report |

## 6. Traceability

Business rules that detail these requirements are in `BUSINESS_LOGIC.md` (BR-…). The tests are grouped by the same areas in
`backend/tests` and next to the pages in `frontend/src`.
