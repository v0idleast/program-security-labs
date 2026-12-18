import type { GradePreview } from '../../api/reviews'
import { describeInterval, formatInterval, gradeButtons, intervalFor, type GradeTone } from '../../lib/review'

const tones: Record<GradeTone, string> = {
  red: 'border-red-200 bg-red-50 text-red-800 hover:bg-red-100 dark:border-red-500/30 dark:bg-red-500/10 dark:text-red-200 dark:hover:bg-red-500/20',
  amber: 'border-amber-200 bg-amber-50 text-amber-800 hover:bg-amber-100 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200 dark:hover:bg-amber-500/20',
  emerald:
    'border-emerald-200 bg-emerald-50 text-emerald-800 hover:bg-emerald-100 dark:border-emerald-500/30 dark:bg-emerald-500/10 dark:text-emerald-200 dark:hover:bg-emerald-500/20',
  sky: 'border-sky-200 bg-sky-50 text-sky-800 hover:bg-sky-100 dark:border-sky-500/30 dark:bg-sky-500/10 dark:text-sky-200 dark:hover:bg-sky-500/20',
}

interface GradeButtonsProps {
  grades: GradePreview[]
  disabled: boolean
  onGrade: (grade: number) => void
}

/** Again / Hard / Good / Easy, each with the interval it would schedule and its shortcut key. */
export function GradeButtons({ grades, disabled, onGrade }: GradeButtonsProps) {
  return (
    <div role="group" aria-label="How well did you remember?" className="grid grid-cols-4 gap-2">
      {gradeButtons.map((button) => {
        const days = intervalFor(grades, button.grade)
        return (
          <button
            key={button.grade}
            type="button"
            disabled={disabled}
            onClick={() => onGrade(button.grade)}
            title={`${button.hint} — key ${button.key}`}
            aria-keyshortcuts={button.key}
            className={`flex flex-col items-center gap-0.5 rounded-xl border px-1 py-2.5 transition focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 disabled:cursor-not-allowed disabled:opacity-60 sm:py-3 ${tones[button.tone]}`}
          >
            <span className="text-sm font-semibold sm:text-base">{button.label}</span>
            {days !== null && (
              <span className="text-xs tabular-nums">
                <span className="sr-only">, next review in {describeInterval(days)}</span>
                <span aria-hidden="true">{formatInterval(days)}</span>
              </span>
            )}
            <kbd aria-hidden="true" className="mt-0.5 hidden rounded border border-current/20 px-1.5 font-sans text-[10px] sm:inline">{button.key}</kbd>
          </button>
        )
      })}
    </div>
  )
}
