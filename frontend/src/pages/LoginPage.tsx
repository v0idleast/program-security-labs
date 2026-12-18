import { useState, type FormEvent } from 'react'
import { Link, Navigate, useLocation, useNavigate } from 'react-router'
import type { TwoFactorChallenge } from '../api/auth'
import { ApiError } from '../api/client'
import { AuthShell } from '../components/AuthShell'
import { FormAlert } from '../components/forms/FormAlert'
import { SubmitButton } from '../components/forms/SubmitButton'
import { TextField } from '../components/forms/TextField'
import { useAuth } from '../hooks/useAuth'
import { redirectTarget } from '../lib/redirect'
import { compactErrors, validateEmail, type FieldErrors } from '../lib/validation'

type Field = 'email' | 'password' | 'code'

export function LoginPage() {
  const { status, login, loginWithCode } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const target = redirectTarget(location.state)

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [challenge, setChallenge] = useState<TwoFactorChallenge | null>(null)
  const [code, setCode] = useState('')
  const [errors, setErrors] = useState<FieldErrors<Field>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)

  if (status === 'authenticated' && !pending) {
    return <Navigate to={target} replace />
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const found = compactErrors<Field>({
      email: validateEmail(email),
      password: password ? undefined : 'Enter your password.',
    })
    setErrors(found)
    setFormError(null)
    if (Object.keys(found).length > 0) return

    setPending(true)
    try {
      const next = await login({ email: email.trim(), password })
      if (next) {
        setChallenge(next)
        setPassword('')
        setPending(false)
      } else {
        navigate(target, { replace: true })
      }
    } catch (error) {
      setFormError(error instanceof ApiError && error.status < 500 ? error.message : 'Could not sign in. Please try again.')
      setPending(false)
    }
  }

  async function handleCode(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setFormError(null)
    setErrors(code.trim() ? {} : { code: 'Enter the code.' })
    if (!code.trim() || !challenge) return

    setPending(true)
    try {
      await loginWithCode(challenge, code.trim())
      navigate(target, { replace: true })
    } catch (error) {
      setFormError(error instanceof ApiError && error.status < 500 ? error.message : 'Could not sign in. Please try again.')
      setCode('')
      setPending(false)
    }
  }

  function startAgain() {
    setChallenge(null)
    setCode('')
    setErrors({})
    setFormError(null)
  }

  if (challenge) {
    return (
      <AuthShell
        title="Enter your code"
        subtitle="Open your authenticator app and type the six digits for StudyForge."
        footer={
          <button type="button" onClick={startAgain} className="font-medium text-indigo-600 hover:underline dark:text-indigo-400">
            Back to email and password
          </button>
        }
      >
        <form noValidate onSubmit={handleCode} className="space-y-4">
          {formError && <FormAlert message={formError} />}
          <TextField
            key="code"
            label="Code"
            name="code"
            autoComplete="one-time-code"
            autoCapitalize="characters"
            spellCheck={false}
            maxLength={40}
            value={code}
            onChange={(e) => setCode(e.target.value)}
            error={errors.code}
            hint="No phone at hand? Type one of your recovery codes instead."
            autoFocus
          />
          <SubmitButton pending={pending}>{pending ? 'Checking…' : 'Confirm'}</SubmitButton>
        </form>
      </AuthShell>
    )
  }

  return (
    <AuthShell
      title="Welcome back"
      subtitle="Sign in to continue your reviews."
      footer={
        <>
          New to StudyForge?{' '}
          <Link to="/register" state={location.state} className="font-medium text-indigo-600 hover:underline dark:text-indigo-400">
            Create an account
          </Link>
        </>
      }
    >
      <form noValidate onSubmit={handleSubmit} className="space-y-4">
        {formError && <FormAlert message={formError} />}
        <TextField
          label="Email"
          type="email"
          name="email"
          autoComplete="email"
          inputMode="email"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          error={errors.email}
          autoFocus
        />
        <TextField
          label="Password"
          type="password"
          name="password"
          autoComplete="current-password"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          error={errors.password}
        />
        <SubmitButton pending={pending}>{pending ? 'Signing in…' : 'Sign in'}</SubmitButton>
      </form>
    </AuthShell>
  )
}
