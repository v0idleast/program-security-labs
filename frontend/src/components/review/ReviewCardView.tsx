import type { DueCard } from '../../api/reviews'
import { clozeSegments } from '../../lib/cloze'
import { cardSurface } from '../../lib/ui'
import { KindBadge, StatusBadge } from '../cards/CardBadges'

interface ReviewCardViewProps {
  card: DueCard
  revealed: boolean
  /** Option the student picked on a multiple-choice card. */
  choice: number | null
  onChoose: (index: number) => void
}

const label = 'text-xs font-medium tracking-wide text-slate-500 uppercase dark:text-slate-400'

/** One flashcard in a review session: the question side, and the answer side once revealed. */
export function ReviewCardView({ card, revealed, choice, onChoose }: ReviewCardViewProps) {
  return (
    <article aria-label="Flashcard" data-focus="card" tabIndex={-1} className={`outline-none ${cardSurface} overflow-hidden`}>
      <div className="flex flex-wrap items-center gap-1.5 border-b border-slate-100 px-4 py-2.5 sm:px-6 dark:border-slate-800">
        <span className="truncate text-sm font-medium text-slate-600 dark:text-slate-300">{card.deckTitle}</span>
        <span className="flex-1" />
        <KindBadge kind={card.kind} />
        <StatusBadge status={card.status} />
      </div>

      <div className="space-y-5 px-4 py-6 sm:px-8 sm:py-10">
        <section aria-label="Question">
          <p className={label}>Question</p>
          <div className="mt-2 text-lg leading-relaxed break-words whitespace-pre-wrap sm:text-xl">
            {card.content.kind === 'Cloze' ? <ClozeText text={card.content.text} revealed={revealed} /> : card.front}
          </div>
          {card.content.kind === 'MultipleChoice' && (
            <Options options={card.content.options} correctIndex={card.content.correctIndex} revealed={revealed} choice={choice} onChoose={onChoose} />
          )}
        </section>

        {revealed && (
          <section aria-label="Answer" data-focus="answer" tabIndex={-1} className="outline-none space-y-2 border-t border-dashed border-slate-200 pt-5 motion-safe:animate-reveal dark:border-slate-700">
            <p className={label}>Answer</p>
            {card.content.kind === 'MultipleChoice' && choice !== null && (
              <p className={`text-sm font-medium ${choice === card.content.correctIndex ? 'text-emerald-700 dark:text-emerald-400' : 'text-red-700 dark:text-red-400'}`}>
                {choice === card.content.correctIndex ? 'Correct!' : 'Not quite.'}
              </p>
            )}
            <p className="text-lg leading-relaxed font-medium break-words whitespace-pre-wrap text-indigo-700 sm:text-xl dark:text-indigo-300">{card.back}</p>
            {card.explanation && <p className="text-sm break-words text-slate-600 dark:text-slate-400">{card.explanation}</p>}
          </section>
        )}
      </div>
    </article>
  )
}

function ClozeText({ text, revealed }: { text: string; revealed: boolean }) {
  return (
    <>
      {clozeSegments(text).map((segment, i) =>
        segment.type === 'text' ? (
          <span key={i}>{segment.text}</span>
        ) : revealed ? (
          <mark key={i} className="rounded bg-indigo-100 px-1 font-semibold text-indigo-800 dark:bg-indigo-500/20 dark:text-indigo-200">
            {segment.gap.answer}
          </mark>
        ) : (
          <span
            key={i}
            className="inline-block min-w-12 rounded border-b-2 border-indigo-400 bg-slate-100 px-1.5 text-center text-slate-500 dark:border-indigo-500 dark:bg-slate-800 dark:text-slate-400"
          >
            {segment.gap.hint ?? '…'}
            <span className="sr-only"> (gap)</span>
          </span>
        ),
      )}
    </>
  )
}

interface OptionsProps {
  options: string[]
  correctIndex: number
  revealed: boolean
  choice: number | null
  onChoose: (index: number) => void
}

function Options({ options, correctIndex, revealed, choice, onChoose }: OptionsProps) {
  return (
    <ol className="mt-4 grid gap-2" aria-label="Options">
      {options.map((option, index) => {
        const isCorrect = revealed && index === correctIndex
        const isWrongChoice = revealed && index === choice && index !== correctIndex
        const tone = isCorrect
          ? 'border-emerald-500 bg-emerald-50 text-emerald-900 dark:border-emerald-500/70 dark:bg-emerald-500/10 dark:text-emerald-200'
          : isWrongChoice
            ? 'border-red-400 bg-red-50 text-red-900 dark:border-red-500/60 dark:bg-red-500/10 dark:text-red-200'
            : 'border-slate-200 hover:border-indigo-400 hover:bg-indigo-50/50 dark:border-slate-700 dark:hover:border-indigo-500 dark:hover:bg-indigo-500/10'
        const letter = String.fromCharCode(65 + index)
        const status = isCorrect ? ' — correct answer' : isWrongChoice ? ' — your choice' : ''
        return (
          <li key={index}>
            <button
              type="button"
              aria-label={`${letter}. ${option}${status}`}
              disabled={revealed}
              onClick={() => onChoose(index)}
              className={`flex w-full items-start gap-3 rounded-lg border px-3 py-2.5 text-left text-base transition disabled:cursor-default ${tone}`}
            >
              <span className="mt-px inline-flex size-6 shrink-0 items-center justify-center rounded-full bg-slate-100 text-xs font-semibold text-slate-600 dark:bg-slate-800 dark:text-slate-300">
                {letter}
              </span>
              <span className="min-w-0 break-words">{option}</span>
            </button>
          </li>
        )
      })}
    </ol>
  )
}
