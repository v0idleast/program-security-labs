# Project policy

Version 1.0, 2026-12-18. Owner: Vladyslav Yampol (developer and maintainer).

## 1. Purpose and scope

The policy defines how StudyForge is developed, checked and changed. It applies to the source code, tests, documentation,
configuration and sample data of this repository. Security rules are kept in `docs/security/`; they are not repeated here.

## 2. Product boundaries

StudyForge turns lecture material into flashcards, schedules their repetition and checks knowledge with quizzes. It runs on one
computer, works without the internet after installation and depends on no paid service. Scanned documents, native mobile
applications and public cloud hosting are outside the project.

## 3. Roles

| Role | Responsibility |
|---|---|
| Developer | Requirements, design, code, tests and documentation; final responsibility for every change |
| Reviewer | Checks documents and changes when one is appointed; otherwise the developer re-reads the whole diff |
| AI assistant | Drafts code, tests and text under rule D-6; has no responsibility of its own |

## 4. Development rules

| ID | Rule | How it is checked |
|---|---|---|
| D-1 | Dependencies between layers point inwards: Api and Infrastructure → Application → Domain | `LayerDependencyTests` |
| D-2 | The state of an entity changes only through its methods; a forbidden transition is an error | domain unit tests |
| D-3 | Controllers hold no business rules and no database queries | review |
| D-4 | Package versions are fixed centrally (`backend/Directory.Packages.props`, `frontend/package-lock.json`) | build |
| D-5 | Tests never call a real AI model or a paid service | CI has neither |
| D-6 | Text and code drafted by an AI assistant are read, run and tested before they are committed; secrets and personal data are never given to it | review |
| D-7 | Generated cards stay drafts until a person accepts them | card state machine tests |

## 5. Version control

| ID | Rule | How it is checked |
|---|---|---|
| V-1 | `main` always builds and passes all tests | GitHub Actions |
| V-2 | Work is done in a branch named `type/short-topic` and reaches `main` through a pull request | repository history |
| V-3 | The first commit starts with `[INIT]`; later ones follow Conventional Commits: `type(scope): summary` | `git log` |
| V-4 | Published history is not rewritten | review |
| V-5 | Secrets, databases, uploaded files and build output are never committed | `.gitignore`, review of the diff |

## 6. Definition of done

A change is finished when the backend builds without warnings, all backend and frontend tests and the linter pass, new rules have
tests (including a test of the forbidden case), and the documents it affects are updated in the same change.

## 7. Documentation

Each fact has one home: requirements in `REQUIREMENTS.md`, processes in `BUSINESS_LOGIC.md`, structure in
`ARCHITECTURE_DESCRIPTION.md` and `../architecture.md`, settings in `../configuration.md`, use and operation in `../manuals/`.
Other documents link to it.

## 8. Changes and exceptions

A change of this policy is a commit that explains its reason. An exception is written into the pull request with its reason and an end
date. The policy is reviewed when the architecture, the team or the way of distribution changes.
