import { useContext } from 'react'
import { ThemeContext, type ThemeContextValue } from '../lib/themeContext'

export function useTheme(): ThemeContextValue {
  const context = useContext(ThemeContext)
  if (!context) {
    throw new Error('useTheme must be used inside <ThemeProvider>')
  }
  return context
}
