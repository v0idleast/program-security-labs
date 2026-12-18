export function Logo() {
  return (
    <span className="inline-flex items-center gap-2 text-lg font-semibold tracking-tight">
      <img src="/favicon.svg" alt="" className="size-7" />
      {/* On phones the header also holds navigation and the user menu, so only the mark is shown. */}
      <span className="sr-only sm:not-sr-only">StudyForge</span>
    </span>
  )
}
