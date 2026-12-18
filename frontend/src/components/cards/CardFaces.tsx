import type { Card } from '../../api/cards'

/** Both sides of a card next to each other, with the options of a multiple-choice card. */
export function CardFaces({ card }: { card: Pick<Card, 'front' | 'back' | 'explanation' | 'content'> }) {
  const options = card.content.kind === 'MultipleChoice' ? card.content : null

  return (
    <div className="grid gap-3 sm:grid-cols-2">
      <div className="min-w-0">
        <p className="text-xs font-medium tracking-wide text-slate-500 uppercase dark:text-slate-400">Front</p>
        <p className="mt-0.5 break-words whitespace-pre-wrap">{card.front}</p>
        {options && (
          <ol className="mt-2 space-y-1 text-sm">
            {options.options.map((option, index) => (
              <li
                key={index}
                className={index === options.correctIndex ? 'font-medium text-emerald-700 dark:text-emerald-400' : 'text-slate-600 dark:text-slate-400'}
              >
                {String.fromCharCode(65 + index)}. {option}
                {index === options.correctIndex && <span className="sr-only"> (correct)</span>}
              </li>
            ))}
          </ol>
        )}
      </div>
      <div className="min-w-0 border-t border-slate-100 pt-3 sm:border-t-0 sm:border-l sm:pt-0 sm:pl-3 dark:border-slate-800">
        <p className="text-xs font-medium tracking-wide text-slate-500 uppercase dark:text-slate-400">Back</p>
        <p className="mt-0.5 break-words whitespace-pre-wrap text-slate-700 dark:text-slate-300">{card.back}</p>
        {card.explanation && <p className="mt-2 text-sm text-slate-500 italic dark:text-slate-400">{card.explanation}</p>}
      </div>
    </div>
  )
}
