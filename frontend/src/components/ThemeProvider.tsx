import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { applyTheme, getInitialTheme, type Theme } from '../lib/theme'
import { ThemeContext } from '../lib/themeContext'

export function ThemeProvider({ children }: { children: ReactNode }) {
  const [theme, setTheme] = useState<Theme>(getInitialTheme)

  useEffect(() => applyTheme(theme), [theme])

  const toggleTheme = useCallback(() => setTheme((t) => (t === 'dark' ? 'light' : 'dark')), [])
  const value = useMemo(() => ({ theme, toggleTheme }), [theme, toggleTheme])

  return <ThemeContext.Provider value={value}>{children}</ThemeContext.Provider>
}
