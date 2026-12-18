import { useState, type FormEvent } from 'react'
import { Link, Navigate, useLocation, useNavigate } from 'react-router'
import { ApiError } from '../api/client'
import { AuthShell } from '../components/AuthShell'
import { FormAlert } from '../components/forms/FormAlert'
import { SubmitButton } from '../components/forms/SubmitButton'
import { TextField } from '../components/forms/TextField'
import { useAuth } from '../hooks/useAuth'
import { redirectTarget } from '../lib/redirect'
import { compactErrors, validateDisplayName, validateEmail, validateNewPassword, type FieldErrors } from '../lib/validation'

type Field = 'displayName' | 'email' | 'password' | 'confirmPassword'

export function RegisterPage() {
  const { status, register } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const target = redirectTarget(location.state)

  const [form, setForm] = useState<Record<Field, string>>({ displayName: '', email: '', password: '', confirmPassword: '' })
  const [errors, setErrors] = useState<FieldErrors<Field>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)

  if (status === 'authenticated' && !pending) {
    return <Navigate to={target} replace />
  }

  const update = (field: Field) => (event: { target: { value: string } }) =>
    setForm((f) => ({ ...f, [field]: event.target.value }))

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const found = compactErrors<Field>({
      displayName: validateDisplayName(form.displayName),
      email: validateEmail(form.email),
      password: validateNewPassword(form.password),
      confirmPassword: form.confirmPassword === form.password ? undefined : 'Passwords do not match.',
    })
    setErrors(found)
    setFormError(null)
    if (Object.keys(found).length > 0) return

    setPending(true)
    try {
      await register({ displayName: form.displayName.trim(), email: form.email.trim(), password: form.password })
      navigate(target, { replace: true })
    } catch (error) {
      if (error instanceof ApiError && error.status === 400 && Object.keys(error.fieldErrors).length > 0) {
        setErrors(error.fieldErrors)
      } else {
        setFormError(error instanceof ApiError && error.status < 500 ? error.message : 'Could not create the account. Please try again.')
      }
      setPending(false)
    }
  }

  return (
    <AuthShell
      title="Create your account"
      subtitle="Free for students. It takes less than a minute."
      footer={
        <>
          Already have an account?{' '}
          <Link to="/login" state={location.state} className="font-medium text-indigo-600 hover:underline dark:text-indigo-400">
            Sign in
          </Link>
        </>
      }
    >
      <form noValidate onSubmit={handleSubmit} className="space-y-4">
        {formError && <FormAlert message={formError} />}
        <TextField
          label="Display name"
          name="displayName"
          autoComplete="nickname"
          maxLength={50}
          value={form.displayName}
          onChange={update('displayName')}
          error={errors.displayName}
          autoFocus
        />
        <TextField
          label="Email"
          type="email"
          name="email"
          autoComplete="email"
          inputMode="email"
          value={form.email}
          onChange={update('email')}
          error={errors.email}
        />
        <TextField
          label="Password"
          type="password"
          name="password"
          autoComplete="new-password"
          maxLength={128}
          value={form.password}
          onChange={update('password')}
          error={errors.password}
          hint="At least 8 characters, with a letter and a digit."
        />
        <TextField
          label="Confirm password"
          type="password"
          name="confirmPassword"
          autoComplete="new-password"
          maxLength={128}
          value={form.confirmPassword}
          onChange={update('confirmPassword')}
          error={errors.confirmPassword}
        />
        <SubmitButton pending={pending}>{pending ? 'Creating account…' : 'Create account'}</SubmitButton>
      </form>
    </AuthShell>
  )
}
