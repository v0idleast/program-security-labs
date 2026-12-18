# Architecture description

Version 1.0, 2026-12-18. Organised by the ideas of ISO/IEC/IEEE 42010:2022: stakeholders, concerns, viewpoints and views.
The detailed views with diagrams are in [architecture.md](../architecture.md).

## 1. System of interest

One computer runs the web client, the server, a SQLite database, a folder of uploaded files, a short-lived document reader process and,
optionally, the Ollama model server.

## 2. Stakeholders and concerns

| Stakeholder | Concerns |
|---|---|
| Student | Privacy of lecture texts, correctness of the schedule, speed, no loss of data |
| Administrator | Simple installation, recovery after a failure, control of accounts |
| Developer | Independent modules, testability, replaceable AI model |

## 3. Viewpoints and views

| Viewpoint | Question it answers | View in `architecture.md` |
|---|---|---|
| Context | What does the system exchange data with? | System context |
| Logical | Which layers and modules exist, and what may depend on what? | Layers and dependency direction |
| Process | What runs in the background and how does it recover? | Background workers, recovery and the database |
| Information | Which data are stored and how are they related? | Data model |
| Security | Where are the trust boundaries? | Security boundaries and data isolation |

## 4. Decisions and reasons

| Decision | Reason | Rejected alternative |
|---|---|---|
| Four layers with ports and adapters | Rules are tested without a database or a model | One project with rules in controllers |
| SQLite | No server to install; a backup is a file | PostgreSQL |
| Local model, rules as a fallback | Privacy, no payment, work without the internet | Cloud model as the main solution |
| Document reader as a separate process | A harmful file cannot stop the server | Reading files inside the server |
| Short access token and rotating refresh token | A stolen token is useful for a short time and reuse is noticed | One long-lived token |

## 5. Consistency

Requirements are met by the module of the same name (for example FR-9 by `ReviewService` and the schedulers). The direction of
dependencies is checked by a test. Known limits: one server instance, one generation at a time.
