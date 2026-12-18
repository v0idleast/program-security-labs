import { quizLimits, type QuizQuestion } from '../../api/quizzes'
import { questionLabels } from '../../lib/quiz'

interface QuizQuestionViewProps {
  question: QuizQuestion
  values: string[]
  onChange: (values: string[]) => void
}

/** One question with its input: text boxes (typed answer, gaps) or options. */
export function QuizQuestionView({ question, values, onChange }: QuizQuestionViewProps) {
  return (
    <fieldset className="min-w-0">
      <legend className="mb-5 w-full min-w-0">
        <span className="block text-xs font-medium tracking-wide text-slate-500 uppercase dark:text-slate-400">{questionLabels[question.kind]}</span>
        <span className="mt-2 block text-lg leading-relaxed break-words whitespace-pre-wrap sm:text-xl">{question.prompt}</span>
      </legend>

      {question.options.length > 0 ? (
        <div className="grid gap-2">
          {question.options.map((option, i) => {
            const checked = values[0] === String(i)
            return (
              <label
                key={i}
                className={`flex cursor-pointer items-start gap-3 rounded-lg border px-3 py-2.5 transition has-focus-visible:outline-2 has-focus-visible:outline-indigo-500 ${
                  checked
                    ? 'border-indigo-500 bg-indigo-50 dark:border-indigo-400 dark:bg-indigo-500/10'
                    : 'border-slate-200 hover:border-indigo-400 dark:border-slate-700 dark:hover:border-indigo-500'
                }`}
              >
                <input
                  type="radio"
                  name={question.id}
                  className="mt-1 size-4 shrink-0 accent-indigo-600"
                  checked={checked}
                  onChange={() => onChange([String(i)])}
                />
                <span className="min-w-0 break-words">{option}</span>
              </label>
            )
          })}
        </div>
      ) : (
        <div className="space-y-3">
          {question.hints.map((hint, i) => {
            const name = question.hints.length === 1 ? 'Your answer' : `Gap ${i + 1}`
            return (
              <label key={i} className="block space-y-1.5">
                <span className="block text-sm font-medium">
                  {name}
                  {hint && <span className="font-normal text-slate-500 dark:text-slate-400"> (hint: {hint})</span>}
                </span>
                <input
                  type="text"
                  value={values[i] ?? ''}
                  maxLength={quizLimits.answer}
                  autoComplete="off"
                  autoCapitalize="off"
                  spellCheck={false}
                  onChange={(e) => onChange(question.hints.map((_, n) => (n === i ? e.target.value : (values[n] ?? ''))))}
                  className="block w-full rounded-lg border border-slate-300 bg-white px-3 py-2.5 text-base shadow-sm outline-hidden focus:border-indigo-500 focus:ring-2 focus:ring-indigo-500/20 dark:border-slate-700 dark:bg-slate-900 dark:focus:border-indigo-400"
                />
              </label>
            )
          })}
        </div>
      )}
    </fieldset>
  )
}
