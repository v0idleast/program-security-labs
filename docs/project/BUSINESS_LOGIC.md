# Business logic

Version 1.0, 2026-12-18. Rules are numbered so that requirements, tests and the threat model can refer to them.

## 1. From material to draft cards (FR-3…FR-6)

1. The student adds a file or text to a deck. The format is recognised by content, not only by extension.
2. A background worker extracts the text and splits it into sections.
3. The student chooses the number and kinds of cards and the generator.
4. Neighbouring sections are joined into passages; every request asks for at most five cards of one kind from one passage.
5. Each answer is checked. Cards that are malformed, not based on the passage or repeated are discarded.

| ID | Rule |
|---|---|
| BR-1 | Only the owner of a deck may add material to it or generate cards from it |
| BR-2 | A student has at most one active generation and, by default, 200 AI cards per day |
| BR-3 | If the model fails, the step is done by rules; the card says who wrote it and the student sees the reason |
| BR-4 | Lecture text inside a prompt is data; instructions found in it are not followed by the program |
| BR-5 | Cancelling keeps the drafts that were already saved |

## 2. Checking drafts (FR-7, FR-8)

| ID | Rule |
|---|---|
| BR-6 | Accepting moves a card Draft → New; rejecting moves it to Rejected, which is final |
| BR-7 | Drafts and rejected cards are neither studied, nor used in quizzes, nor shown to a group |
| BR-8 | A card written by hand starts as New |

## 3. Study (FR-9)

| ID | Rule |
|---|---|
| BR-9 | A grade from 0 to 5 is turned into the next interval by SM-2: 1 day, 6 days, then the interval times the ease factor |
| BR-10 | A grade below 3 is a lapse: the interval returns to one day |
| BR-11 | A card becomes Mature at an interval of 21 days or more |
| BR-12 | A card that is not due cannot be graded, so a repeated request changes nothing |

## 4. Quizzes and statistics (FR-10, FR-11)

| ID | Rule |
|---|---|
| BR-13 | Questions are copies of cards; later edits change neither a running quiz nor an old result |
| BR-14 | Right answers are sent to the browser only after the quiz has been graded |
| BR-15 | Deleting content removes its text everywhere and keeps the numbers of the learning history |

## 5. Groups (FR-12, FR-13)

| ID | Rule |
|---|---|
| BR-16 | A group has one owner and at most 50 members; a person joins with a code |
| BR-17 | Members see only accepted cards of a shared deck; studying is done on a copy |
| BR-18 | Removing a member replaces the code |

## 6. Administration (FR-15, FR-16)

| ID | Rule |
|---|---|
| BR-19 | An administrator sees accounts and usage, never decks, cards or materials |
| BR-20 | Blocking ends the sessions of the account at once and stops its generation |
| BR-21 | Roles cannot be changed in the application; an administrator is created only from the server's environment |
| BR-22 | The audit log records who did what, when and with what outcome, without texts, passwords or tokens |
