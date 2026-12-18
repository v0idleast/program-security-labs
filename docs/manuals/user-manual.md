# StudyForge — User manual

For students who use StudyForge in a web browser. It explains every task from creating an account to studying with a group. Installing and
running the server is described in the [system programmer manual](system-programmer-manual.md) and the [operator manual](operator-manual.md).

The screenshots show invented demonstration data.

## Contents

1. [What StudyForge does](#1-what-studyforge-does)
2. [Getting started: account and sign-in](#2-getting-started-account-and-sign-in)
3. [Finding your way](#3-finding-your-way)
4. [Decks](#4-decks)
5. [Writing cards by hand](#5-writing-cards-by-hand)
6. [Study materials](#6-study-materials)
7. [Generating cards: AI or rules](#7-generating-cards-ai-or-rules)
8. [Reviewing drafts](#8-reviewing-drafts)
9. [Studying with spaced repetition](#9-studying-with-spaced-repetition)
10. [Quizzes](#10-quizzes)
11. [Statistics](#11-statistics)
12. [Study groups](#12-study-groups)
13. [Import and export](#13-import-and-export)
14. [Account, privacy and deleting](#14-account-privacy-and-deleting)
15. [Common messages and what to do](#15-common-messages-and-what-to-do)
16. [Keyboard shortcuts](#16-keyboard-shortcuts)

## 1. What StudyForge does

You collect **cards** in **decks**, one deck per course or topic. A card asks something and you try to remember the answer. StudyForge
shows each card again just before you would forget it — soon after you learn it, then at longer and longer intervals. This is called
*spaced repetition* and needs far less time than rereading notes.

You can write cards yourself, or let StudyForge draft them from your lecture notes. Drafts are written by an AI model that runs on the same
computer as StudyForge (your text is not sent anywhere) or, if no model is available, by simple rules. **A draft is only a suggestion**: you
read it next to the text it came from and accept, correct or reject it. Only accepted cards are studied.

Three kinds of cards exist:

| Kind | Front | Back | Example |
|---|---|---|---|
| Basic | A question | The answer | *What is osmosis?* → *Diffusion of water through a membrane* |
| Cloze | A sentence with gaps | The full sentence | *The [...] of a cell contains its [...].* → nucleus, DNA |
| Multiple choice | A question and 2–6 options | The right option | *Which organelle makes most ATP?* Mitochondrion / Ribosome / … |

## 2. Getting started: account and sign-in

![Sign-in page](../screenshots/login.png)

**Create an account.** Open the address you were given (on your own computer: http://localhost:5173), choose **Sign up** and enter:

- **Display name** — 2–50 characters; group members see it.
- **Email** — used to sign in; other students never see it.
- **Password** — 8–128 characters with at least one letter and one digit — and **Confirm password**.

You are signed in at once as a student.

**Sign in** with **Log in**. After five wrong passwords or codes your account is locked for 15 minutes. The message for a wrong email and a wrong
password is the same on purpose.

**Staying signed in.** You stay signed in for up to 7 days without activity, also after closing the browser and after the server restarts.
**Sign out** in the top bar ends the session in this browser.

**Two-factor sign-in.** Under **Account** choose **Turn on**, type your password, scan the picture with an authenticator app and type its code. Save the ten
recovery codes: each lets you in once without the phone. From then on StudyForge asks for a code after the password.

**Change the password** under **Account**; all other devices are signed out.

**Forgotten password.** StudyForge has no password reset. Ask the administrator of your installation.

## 3. Finding your way

![Dashboard](../screenshots/dashboard.png)

The top bar has **Home**, **Decks**, **Review**, **Groups** and **Statistics**, your name (opens your account), **Sign out** and the moon/sun
button for the **dark theme**. Administrators also see **Admin**.

**Home** (the dashboard) shows how many cards are due today, your streak of study days, your retention over the last 30 days and a calendar of
the last 26 weeks. **Start review** begins today's session.

StudyForge works on phones too: on a narrow screen the menu moves under the logo.

![Dashboard on a phone](../screenshots/mobile-dashboard.png)

## 4. Decks

![Decks list](../screenshots/decks.png)

**Decks** lists your decks with their number of cards. Search by title, subject or tag; switch between **Active** and **Archived**.

- **New deck**: a title (1–100 characters), optionally a subject and up to 10 tags (e.g. `exam`, `cells`). Tags group weak topics in the
  statistics.
- **Review all** starts a session with due cards of all decks.

Open a deck to see its page:

![Deck page with cards](../screenshots/deck-cards.png)

| Element | Use |
|---|---|
| **Study now** (with the number due) | Review this deck only |
| **Add card** | Write a card by hand |
| **Edit** | Change title, subject, tags |
| **Import / export** | Download the deck or add cards from a file |
| **Archive** | Put the deck away: it becomes read-only, its cards are not reviewed, its history stays. **Restore** brings it back |
| **Delete** | Delete the deck with its cards and materials (asks first; cannot be undone) |
| Tabs | **Cards** (all cards, filter by state), **Materials**, **Drafts**, **Quizzes** |

Card states you will see:

| State | Meaning |
|---|---|
| Draft | Generated or imported as a draft; waits for your decision; not studied |
| New | Accepted or written by you; not reviewed yet |
| Learning | Being learnt; next review within 3 weeks |
| Mature | Well known; next review in 3 weeks or more |
| Suspended | Paused by you: not reviewed until you choose **Unsuspend** |
| Rejected | A draft you rejected; kept so it is not suggested again; cannot be edited |

Long decks are shown 50 cards per page.

## 5. Writing cards by hand

![Card editor with a cloze card and its preview](../screenshots/card-editor.png)

On a deck choose **Add card** and pick the **Card type**:

- **Basic**: question and answer.
- **Cloze**: write the sentence and mark each gap as `{{c1::answer}}`, numbering the gaps `c1`, `c2`, …. A hint shown in the gap is added
  after a second `::`: `{{c2::cell::where?}}`. Select a word and use **Make gap from selection** to insert the marks.
- **Multiple choice**: a question, 2–6 options, and the right one marked.

**Explanation (optional)** is shown after you answer. The **Preview** shows both sides as they will appear. **Add card** saves it, **Add &
write another** saves it and clears the form. Hand-written cards are *New* at once.

To change a card later use **Edit** on it; the kind of a card cannot change. Archived decks cannot be changed.

## 6. Study materials

![Materials tab with an uploaded PDF and its sections](../screenshots/materials.png)

The **Materials** tab of a deck holds lecture texts that cards can be generated from.

- **Upload file**: drop files on the area or **choose files**. Accepted: PDF with selectable text, DOCX, TXT or Markdown, up to 10 MB each.
- **Paste text**: an optional title and 20–200 000 characters of text.

The status changes from **Queued** through **Extracting text** to **Text ready** within seconds; you can leave the page meanwhile. **Show
text** lists the sections StudyForge found (by headings) with their size. **Delete** removes the material and its file; cards made from it stay.

If reading fails, the material shows why and offers **Retry**:

| Reason | What to do |
|---|---|
| No text layer (scanned PDF) | Use a PDF with selectable text, or paste the text |
| Password-protected PDF | Remove the password |
| Damaged, too complex, or took too long | Save the document again from its program, or split it |
| More than 300 pages or 2 million characters | Split the document |

Headings help: in Word use the *Heading* styles; in text files Markdown headings (`# Topic`) or numbered headings (`1.2 Structure`).

## 7. Generating cards: AI or rules

On a material with **Text ready**, choose **Generate cards**:

![Generate dialog: AI model or rules, model choice, card kinds and number](../screenshots/generate-dialog.png)

1. **Who writes the cards?**
   - **AI model** — runs on this computer; takes a minute or more; writes all three kinds.
   - **Rule-based (no AI)** — instant, but only finds definitions such as "X is a …" and writes basic and cloze cards.
   If the AI is not available the dialog says so and offers **Check again**.
2. **Model** (when several are installed): *Qwen3 8B* writes better cards, *Qwen3 4B* is about twice as fast with more cards to fix.
3. **Card kinds** and **Number of cards** (up to 30). The dialog estimates the waiting time and shows how many AI cards you have left today.

![Generation in progress](../screenshots/generation-progress.png)

Progress appears on the material ("4 of 10 cards · qwen3:8b", time left). You can leave the page, or **Cancel generation**: drafts made
so far are kept. One generation per student runs at a time.

Things to know:

- Cards are spread over the whole document. **Generate more cards** starts with parts not used yet.
- You may get fewer cards than requested from a short text, because repeated and unsupported cards are removed.
- If the AI stops working during a job, rules continue and the material says why ("Rule-based · no AI").
- Every card keeps a badge of who wrote it: **AI · qwen3:8b**, **Rule-based** or none for your own cards.
- There is a daily limit of AI cards per student (200 by default, counted per UTC day). Rule-based cards do not count.

## 8. Reviewing drafts

![Drafts tab: an AI card next to its source passage](../screenshots/drafts.png)

The **Drafts** tab shows every draft with **Show source**: the passage of your material it was made from, with the section heading.

> Generated cards can be wrong. Check each one against its source before you accept it; only accepted cards appear in reviews.

For each draft: **Accept**, **Reject**, **Edit** (correct it, then accept) or **Delete**. Filter by **AI** or **Rule-based**; **Accept N
AI cards** accepts all drafts of that filter at once — use it only after reading them.

Check especially: is the fact right, is there exactly one correct option, is the language correct, is the answer not given away by the
question?

## 9. Studying with spaced repetition

Choose **Review** in the top bar (all decks), **Review all** on the decks list, or **Study now** on a deck.

![A card with its question](../screenshots/review-question.png)

1. Read the question and answer it in your head.
2. **Show answer** (or Space / Enter).
3. Grade yourself honestly:

![Answer and grade buttons](../screenshots/review-answer.png)

| Button | Key | Means | Effect |
|---|---|---|---|
| **Again** | 1 | Forgot it | The card starts again tomorrow |
| **Hard** | 2 | Remembered with effort | Card scheduled; future intervals grow more slowly |
| **Good** | 3 | Remembered | Card scheduled normally |
| **Easy** | 4 | Knew it at once | Card scheduled; future intervals grow faster |

Each button shows the interval it gives (e.g. *11d*). Hard, Good and Easy often show the same next interval: the difference appears from the
following review on, because your grade changes the card's *ease*.

- A session contains the cards due today (most overdue first) and up to **20 new cards per day** (the administrator may set another number).
- Each card can be graded once a day. **End session** stops at any time; the summary shows remembered and forgotten cards.
- "Today" follows your computer's time zone.

## 10. Quizzes

A quiz tests a deck without changing your review schedule. On a deck open **Quizzes** → **New quiz**, choose the number of questions (up to
50) and the **Kinds of questions**.

![Quizzes tab with history](../screenshots/quizzes-tab.png)

- Questions are picked at random from accepted, not suspended cards; cards you find hard come up more often.
- Basic cards become typed answers, cloze cards gaps to fill, multiple-choice cards options.
- Answers are saved as you go (**Answers saved**): you can close the page and continue later. A quiz not finished within 24 hours is given up.
- **Finish quiz** grades it; unanswered questions count as wrong.

![A quiz question](../screenshots/quiz-question.png)

![Quiz result with a wrong answer and the right one](../screenshots/quiz-results.png)

**How typed answers are checked** — by fixed rules, not by AI:

- Case, punctuation and articles (*a*, *the*) do not matter; one small typing mistake in a longer word is forgiven.
- Every word must be there, in the same order. Numbers, formulas and short answers with symbols (`1945`, `F = ma`, `C++`) must match exactly.
- Differences that change the meaning are never accepted, however small: *increases*/*decreases*, *possible*/*impossible*.
- Equivalent spellings are accepted: *can't*/*cannot*, *seven*/*7*.
- **Not recognised**: synonyms (*car*/*automobile*), abbreviations (*DNA*/*deoxyribonucleic acid*), another word order. For long free-text
  answers choose other kinds of questions.

## 11. Statistics

**Statistics** in the top bar; choose the period (the last 7, 30 or 90 days, 6 months or a year) and one deck or all.

![Statistics page](../screenshots/statistics.png)

| Figure | Meaning |
|---|---|
| Due today | Cards in today's review queue |
| Streak | Days in a row with at least one review, ending today or yesterday |
| Retention | Share of reviews graded Hard, Good or Easy |
| Study time | Time spent answering (each answer counts at most 10 minutes) |
| Mastery | Share of your studied cards that are Mature |
| Quiz accuracy | Right answers of all questions in finished quizzes |
| Weakest topics | Sections of your materials and deck tags with an average grade below Good |

Archived decks keep their history; deleted cards and decks keep their numbers but lose their text. Unfinished quizzes are not counted.

## 12. Study groups

![Groups list](../screenshots/groups.png)

**Groups** → **New group** creates a group that you own; **Join with a code** joins another student's group (the owner gives you the code).

![Group page with shared deck, leaderboard and members](../screenshots/group.png)

| You can | Owner | Member |
|---|---|---|
| See members, shared decks, leaderboard | yes | yes |
| **Share a deck** (one of your own active decks) | yes | yes |
| **View** or **Copy to my decks** a shared deck | yes | yes |
| Stop sharing a deck | any deck | your own |
| See and **Copy code**, replace the code, rename, remove members, delete the group | yes | – |
| **Leave group** | – (delete it instead) | yes |

![Read-only view of a shared deck](../screenshots/shared-deck.png)

- Others see only your **accepted** cards — not drafts, materials, your progress or your email.
- To study a shared deck, **copy** it: the copy is yours, with your own schedule, quizzes and statistics. All its cards start as New. Later
  changes of the original do not reach the copy; to get a newer version delete your copy and copy again.
- The **leaderboard** counts reviews since Monday in all decks, then the streak, in UTC days.
- A group has at most 50 members. When somebody is removed, the code is replaced.

## 13. Import and export

![Import / export dialog of a deck](../screenshots/export-dialog.png)

**Export**: on a deck choose **Import / export**, then

- **StudyForge file (JSON)** — title, subject, tags and cards; best for a backup or for passing the deck on;
- **Table (CSV)** — cards only, for Excel and other programs.

Kept: all three kinds of cards, explanations, drafts, suspended cards and who wrote each card. Not kept: your learning progress, review
history, quizzes, materials and rejected cards.

**Import**: **Import** on the decks list (creates a new deck) or **Import cards** in a deck's dialog (adds to it). Choose a `.json` or `.csv`
file of up to 5 MB and 2000 cards. StudyForge checks it first:

![Import preview with a duplicate and an error](../screenshots/import-preview.png)

Nothing is saved until you choose **Import N cards**. Duplicates (same kind, front and back, ignoring case and spacing) and cards with
errors are skipped and listed with their row. Imported cards start as New (drafts stay drafts, suspended cards suspended). Who wrote a card
is only a claim of the file, so such cards are marked *From a file, not verified*.

**CSV format.** The first row names the columns; `question` and `answer` are enough:

| Column | Content |
|---|---|
| `kind` | `Basic` (default), `Cloze` or `MultipleChoice` |
| `question` | Question, or the cloze text with `{{c1::…}}` gaps |
| `answer` | Answer (basic cards) |
| `option1` … `option6`, `correct` | Options of a multiple-choice card and the number of the right one (1–6) |
| `explanation` | Optional explanation |
| `status` | `Draft` or `Suspended` (otherwise New) |
| `origin`, `provider`, `model` | Who wrote the card (optional) |

Commas, semicolons or tabs as separators and UTF-8, UTF-16 or Windows-1251 are recognised, so a file saved by Excel works. Text that a
spreadsheet could take for a formula (starting with `=`, `+`, `-`, `@`) is written with a leading apostrophe and read back without it.

## 14. Account, privacy and deleting

- Click your name for your **Account**: display name, email, role and the date you joined. You can change the password and turn on
  two-factor sign-in there. Deleting the account is not possible in this version.
- Your decks, cards, materials, quizzes and statistics are visible only to you. Group members see only what you share; administrators see
  your name, email and how many AI cards you generated, never your decks or texts.
- AI drafts are made on the computer that runs StudyForge; your lecture text is not sent to any outside service.
- **Deleting is permanent.** What remains:

| You delete | Gone at once | Stays, without any text |
|---|---|---|
| A card | The card, its schedule, its text in finished quizzes | Your review history; right/wrong in finished quizzes |
| A deck | Cards, materials, files, shares, unfinished quizzes | Review history; date and score of finished quizzes ("Deleted deck") |
| A material | Its text and file | Cards made from it; AI cards already counted today |

- If an administrator blocks your account you are signed out at once and cannot sign in; your data stays and comes back when you are
  unblocked. Decks you shared are hidden from your groups meanwhile.

## 15. Common messages and what to do

| Message | What to do |
|---|---|
| *Invalid email or password.* | Check both; after 5 attempts wait 15 minutes |
| *Too many failed sign-in attempts. Try again in a few minutes.* | Wait |
| *This account is blocked. Contact an administrator.* | Ask the administrator |
| *Your session has expired. Please sign in again.* | Sign in; this happens after 7 days without activity or after signing out elsewhere |
| *Ollama is not running, so the AI model cannot be used.* | Use rule-based cards, or ask whoever runs StudyForge to start Ollama |
| *Cards are already being generated for you …* | Wait for, or cancel, your running generation |
| Daily AI limit reached | Use rule-based cards or try after midnight UTC |
| *This PDF has no text layer …* | Use a PDF with selectable text or paste the text |
| A card cannot be graded again today | Each card is graded once per day; it comes back on its due date |
| The deck is archived | Restore it to change it or to start a quiz |

More technical causes are listed in [troubleshooting](../troubleshooting.md).

## 16. Keyboard shortcuts

| Where | Key | Action |
|---|---|---|
| Review | Space or Enter | Show the answer |
| Review | 1 / 2 / 3 / 4 | Again / Hard / Good / Easy |
| Deck tabs | ← / → | Previous / next tab |
| Dialogs | Esc | Close |
| Every page | Tab from the top | "Skip to content" link |
