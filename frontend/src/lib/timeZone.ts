/** IANA name of the browser's time zone. It decides when "today" starts: due cards, the daily number of new cards, streak and charts. */
export function browserTimeZone(): string | undefined {
  return Intl.DateTimeFormat().resolvedOptions().timeZone || undefined
}
