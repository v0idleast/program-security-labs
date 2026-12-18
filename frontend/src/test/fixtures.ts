import type { Card } from '../api/cards'
import type { Deck } from '../api/decks'
import type { StudyDocument } from '../api/documents'
import type { AiStatus, GenerationJob } from '../api/generation'
import type { Group, Leaderboard, SharedDeck } from '../api/groups'
import type { Quiz, QuizQuestion, QuizSummary } from '../api/quizzes'
import { reviewQueuePath, type DueCard, type ReviewQueue } from '../api/reviews'
import type { StatsOverview } from '../api/stats'
import { sampleUser } from './fetchMock'

export const deckId = 'd0000000-0000-4000-8000-000000000001'

export function sampleDeck(overrides: Partial<Deck> = {}): Deck {
  return {
    id: deckId,
    title: 'Cell biology',
    subject: 'BIO-101',
    tags: ['exam'],
    isArchived: false,
    isCopy: false,
    sharedGroupCount: 0,
    cardCount: 2,
    cardCounts: { Draft: 1, New: 1, Learning: 0, Mature: 0, Suspended: 0, Rejected: 0 },
    createdAt: '2026-12-01T10:00:00Z',
    updatedAt: '2026-12-01T10:00:00Z',
    ...overrides,
  }
}

export function sampleCard(overrides: Partial<Card> = {}): Card {
  return {
    id: 'c0000000-0000-4000-8000-000000000001',
    deckId,
    kind: 'Basic',
    status: 'New',
    origin: 'Manual',
    provider: null,
    model: null,
    isImported: false,
    chunkId: null,
    front: 'What is a cell?',
    back: 'The basic unit of life',
    explanation: null,
    content: { kind: 'Basic', question: 'What is a cell?', answer: 'The basic unit of life' },
    createdAt: '2026-12-01T10:00:00Z',
    updatedAt: '2026-12-01T10:00:00Z',
    ...overrides,
  }
}

export function sampleDueCard(overrides: Partial<DueCard> = {}): DueCard {
  return {
    cardId: 'c0000000-0000-4000-8000-000000000001',
    deckId,
    deckTitle: 'Cell biology',
    kind: 'Basic',
    status: 'New',
    front: 'What is a cell?',
    back: 'The basic unit of life',
    explanation: null,
    content: { kind: 'Basic', question: 'What is a cell?', answer: 'The basic unit of life' },
    isNew: true,
    intervalDays: 0,
    easeFactor: 2.5,
    repetitions: 0,
    dueAt: null,
    grades: [
      { grade: 1, intervalDays: 1 },
      { grade: 3, intervalDays: 1 },
      { grade: 4, intervalDays: 1 },
      { grade: 5, intervalDays: 1 },
    ],
    ...overrides,
  }
}

/** Key of the review queue in `mockApi`; the request names the time zone of the machine that runs the tests. */
export const queueRoute = (deck: string | null = null) => `GET /api${reviewQueuePath(deck)}`

export function sampleQueue(cards: DueCard[], overrides: Partial<ReviewQueue> = {}): ReviewQueue {
  return {
    scheduler: 'Sm2',
    dueCount: cards.filter((c) => !c.isNew).length,
    newCount: cards.filter((c) => c.isNew).length,
    newCardsPerDay: 20,
    newCardsLeftToday: 20,
    cards,
    ...overrides,
  }
}

export function sampleDocument(overrides: Partial<StudyDocument> = {}): StudyDocument {
  return {
    id: 'f0000000-0000-4000-8000-000000000001',
    deckId,
    fileName: 'cell-membrane-uk.pdf',
    fileType: 'Pdf',
    isPasted: false,
    sizeBytes: 35_000,
    status: 'Chunked',
    errorMessage: null,
    pageCount: 2,
    characterCount: 3900,
    chunkCount: 8,
    createdAt: '2026-12-03T10:00:00Z',
    updatedAt: '2026-12-03T10:00:05Z',
    processedAt: '2026-12-03T10:00:05Z',
    ...overrides,
  }
}

export function sampleAiStatus(overrides: Partial<AiStatus> = {}): AiStatus {
  return {
    provider: 'Ollama',
    isAvailable: true,
    reason: null,
    models: [
      { name: 'qwen3:8b', label: 'Qwen3 8B', description: 'Better cards, slower', isDefault: true, isInstalled: true, secondsPerCardFast: 5, secondsPerCardSlow: 10 },
      { name: 'qwen3:4b', label: 'Qwen3 4B', description: 'Faster', isDefault: false, isInstalled: true, secondsPerCardFast: 2.5, secondsPerCardSlow: 6 },
    ],
    quota: { limit: 200, used: 0, remaining: 200 },
    maxCardsPerJob: 30,
    activeJobId: null,
    ...overrides,
  }
}

export function sampleJob(overrides: Partial<GenerationJob> = {}): GenerationJob {
  return {
    id: 'a0000000-0000-4000-8000-000000000001',
    documentId: 'f0000000-0000-4000-8000-000000000001',
    status: 'Running',
    requestedCount: 10,
    kinds: ['Basic'],
    requestedGenerator: 'Auto',
    provider: 'Ollama',
    model: 'qwen3:8b',
    aiCards: 0,
    ruleCards: 0,
    discardedCards: 0,
    fallbackReason: null,
    errorMessage: null,
    jobsAhead: 0,
    estimatedSecondsLeft: 70,
    createdAt: '2026-12-07T10:00:00Z',
    startedAt: '2026-12-07T10:00:01Z',
    finishedAt: null,
    ...overrides,
  }
}

export const quizId = 'b0000000-0000-4000-8000-000000000001'

export function sampleQuestion(overrides: Partial<QuizQuestion> = {}): QuizQuestion {
  return {
    id: 'q-basic',
    order: 1,
    kind: 'Basic',
    prompt: 'Powerhouse of the cell?',
    options: [],
    hints: [null],
    givenAnswers: [],
    result: null,
    ...overrides,
  }
}

export function sampleQuiz(questions: QuizQuestion[], summary: Partial<QuizSummary> = {}): Quiz {
  return {
    deckId,
    deckTitle: 'Cell biology',
    summary: {
      id: quizId,
      status: 'InProgress',
      questionCount: questions.length,
      score: null,
      percent: null,
      startedAt: '2026-12-08T10:00:00Z',
      expiresAt: '2026-12-09T10:00:00Z',
      finishedAt: null,
      ...summary,
    },
    questions,
  }
}

/** A student without any history; tests override what they need. */
export function sampleOverview(overrides: Partial<StatsOverview> = {}): StatsOverview {
  return {
    from: '2026-12-02',
    to: '2026-12-08',
    hasHistory: false,
    due: { today: 0, reviews: 0, newCards: 0, thisWeek: 0 },
    streak: { current: 0, longest: 0, studiedToday: false },
    cards: { new: 0, learning: 0, mature: 0, total: 0, suspended: 0, masteryPercent: null },
    reviews: { total: 0, remembered: 0, accuracyPercent: null, studyDays: 0, elapsedMs: 0, byGrade: {} },
    days: [2, 3, 4, 5, 6, 7, 8].map((d) => ({ date: `2026-12-0${d}`, reviews: 0, remembered: 0 })),
    quizzes: { completed: 0, questions: 0, correct: 0, accuracyPercent: null, bestPercent: null },
    quizAttempts: [],
    decks: [],
    ...overrides,
  }
}

export const groupId = 'e0000000-0000-4000-8000-000000000001'

export function sampleSharedDeck(overrides: Partial<SharedDeck> = {}): SharedDeck {
  return {
    deckId,
    title: 'Cell biology',
    subject: 'BIO-101',
    tags: ['exam'],
    ownerName: 'Olena',
    isMine: false,
    isHidden: false,
    cardCount: 2,
    sharedAt: '2026-12-08T10:00:00Z',
    myCopyId: null,
    ...overrides,
  }
}

/** A group seen by an ordinary member (the signed-in sample user). */
export function sampleGroup(overrides: Partial<Group> = {}): Group {
  return {
    id: groupId,
    name: 'Biology group',
    role: 'Member',
    joinCode: null,
    members: [
      { userId: 'olena', displayName: 'Olena', role: 'Owner', joinedAt: '2026-12-08T09:00:00Z' },
      { userId: sampleUser.id, displayName: 'Ann Smith', role: 'Member', joinedAt: '2026-12-08T10:00:00Z' },
    ],
    decks: [sampleSharedDeck()],
    ...overrides,
  }
}

/** The same group seen by its owner. */
export function ownedGroup(overrides: Partial<Group> = {}): Group {
  return sampleGroup({
    role: 'Owner',
    joinCode: 'ABCD2345',
    members: [
      { userId: sampleUser.id, displayName: 'Ann Smith', role: 'Owner', joinedAt: '2026-12-08T09:00:00Z' },
      { userId: 'taras', displayName: 'Taras', role: 'Member', joinedAt: '2026-12-08T10:00:00Z' },
    ],
    ...overrides,
  })
}

export const sampleLeaderboard: Leaderboard = {
  weekStart: '2026-12-07',
  entries: [
    { rank: 1, userId: 'olena', displayName: 'Olena', reviews: 12, streak: 3, isMe: false },
    { rank: 2, userId: sampleUser.id, displayName: 'Ann Smith', reviews: 5, streak: 1, isMe: true },
  ],
}
