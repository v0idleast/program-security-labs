# StudyForge documentation

| Document | Audience | Content |
|---|---|---|
| [Project policy](project/PROJECT_POLICY.md) | Developers, reviewers | Boundaries, roles, development and version-control rules, definition of done |
| [Requirements](project/REQUIREMENTS.md) | Everyone | Users' needs, constraints, functional and quality requirements with their verification |
| [Business logic](project/BUSINESS_LOGIC.md) | Developers, testers | Processes and numbered business rules |
| [Architecture description](project/ARCHITECTURE_DESCRIPTION.md) | Developers, reviewers | Stakeholders, concerns, viewpoints, decisions |
| [Security documentation](security/README.md) | Developers, administrators | Security policy, privacy policy, threat model, access control, cryptography, logging and recovery |
| [User manual](manuals/user-manual.md) | Students | Account, decks, cards, materials, generation, drafts, reviews, quizzes, statistics, groups, import/export |
| [Operator manual](manuals/operator-manual.md) | Whoever runs the installation | Start/stop, routine checks, AI availability, blocking and limits, audit log, backups, incidents |
| [System programmer manual](manuals/system-programmer-manual.md) | Whoever installs and configures it | Requirements, installation, configuration, database, Ollama and models, administrators, deployment, security |
| [Programmer manual](manuals/programmer-manual.md) | Developers | Source layout, design patterns, build and test, conventions, migrations, extension points, CI |
| [Architecture](architecture.md) | Developers, reviewers | Layers, components, state machines, sequences, data model (Mermaid) |
| [API guide](api.md) | Integrators, developers | Conventions, authentication, errors, endpoints, limits; Swagger at `/swagger` |
| [Configuration reference](configuration.md) | System programmers | Every setting and environment variable with defaults and ranges |
| [Troubleshooting](troubleshooting.md) | Everyone | Symptoms, causes, remedies |
| [Hardening report](hardening-report.md) | Reviewers | What was tested and measured, defects fixed, accepted limitations |

## Screenshots

All screenshots were taken from the demonstration data (`./scripts/run-demo.sh --reset`) with invented accounts, at 1280 × 800 px
(desktop, some full-page) or 375 × 812 px at 2× (phone), in the light theme unless named `-dark`. They contain no real accounts, documents,
tokens or paths.

| File | Shows |
|---|---|
| [landing.png](screenshots/landing.png) | Start page for visitors |
| [login.png](screenshots/login.png) | Sign-in |
| [dashboard.png](screenshots/dashboard.png) | Home: due today, streak, retention, review calendar |
| [dashboard-dark.png](screenshots/dashboard-dark.png) | Home in the dark theme |
| [decks.png](screenshots/decks.png) | Decks list |
| [deck-cards.png](screenshots/deck-cards.png) | Deck page, Cards tab |
| [deck-dark.png](screenshots/deck-dark.png) | Ukrainian deck in the dark theme |
| [card-editor.png](screenshots/card-editor.png) | Cloze card editor with preview |
| [materials.png](screenshots/materials.png) | Materials tab: uploaded PDF and its sections |
| [generate-dialog.png](screenshots/generate-dialog.png) | Generate dialog: AI or rules, model, kinds, number |
| [generation-progress.png](screenshots/generation-progress.png) | Generation in progress with a local model |
| [drafts.png](screenshots/drafts.png) | Drafts tab: AI card beside its source passage |
| [review-question.png](screenshots/review-question.png) | Review session, question |
| [review-answer.png](screenshots/review-answer.png) | Review session, answer and grade buttons |
| [review-dark.png](screenshots/review-dark.png) | Review session in the dark theme |
| [quizzes-tab.png](screenshots/quizzes-tab.png) | Quizzes tab with history |
| [quiz-question.png](screenshots/quiz-question.png) | Quiz question |
| [quiz-results.png](screenshots/quiz-results.png) | Quiz result with explanations |
| [statistics.png](screenshots/statistics.png) | Statistics page (full page) |
| [groups.png](screenshots/groups.png) | Groups list |
| [group.png](screenshots/group.png) | Group: shared deck, leaderboard, members |
| [shared-deck.png](screenshots/shared-deck.png) | Read-only view of a shared deck |
| [export-dialog.png](screenshots/export-dialog.png) | Import / export dialog of a deck |
| [import-preview.png](screenshots/import-preview.png) | Import preview with a duplicate and an invalid row |
| [admin-users.png](screenshots/admin-users.png) | Administration: accounts |
| [admin-ai.png](screenshots/admin-ai.png) | Administration: AI provider, models, usage (full page) |
| [admin-audit.png](screenshots/admin-audit.png) | Administration: audit log |
| [mobile-dashboard.png](screenshots/mobile-dashboard.png) | Home on a phone |
| [mobile-deck.png](screenshots/mobile-deck.png) | Deck page on a phone |
| [mobile-review.png](screenshots/mobile-review.png) | Review on a phone |
