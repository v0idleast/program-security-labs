/** RFC 7807 problem document returned by the backend for every error. */
export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  /** Field errors of a validation problem (HTTP 400), keyed by field name. */
  errors?: Record<string, string[]>
}

export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails | null

  constructor(status: number, problem: ProblemDetails | null) {
    super(
      problem?.detail ??
        (status === 429 ? 'Too many attempts. Please wait a minute and try again.' : undefined) ??
        problem?.title ??
        `Request failed with status ${status}`,
    )
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }

  /** First error message per field, with camelCase keys (`Email` → `email`). */
  get fieldErrors(): Record<string, string> {
    const result: Record<string, string> = {}
    for (const [key, messages] of Object.entries(this.problem?.errors ?? {})) {
      if (messages.length > 0) {
        result[key.charAt(0).toLowerCase() + key.slice(1)] = messages[0]
      }
    }
    return result
  }
}

/** Base path of the backend; the Vite dev server proxies it to ASP.NET Core. */
const API_BASE = '/api'

/**
 * The access token lives only in memory (never localStorage), so injected scripts cannot read it
 * from storage. The long-lived refresh token is an HTTP-only cookie the browser sends to /api/auth.
 */
let accessToken: string | null = null
let refreshAccessToken: (() => Promise<string | null>) | null = null

export function setAccessToken(token: string | null) {
  accessToken = token
}

/** Called once by the auth provider: how to obtain a new access token after a 401. */
export function setRefreshHandler(handler: (() => Promise<string | null>) | null) {
  refreshAccessToken = handler
}

export interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE'
  /** JSON-serialisable value, or `FormData` for a multipart upload. */
  body?: unknown
  signal?: AbortSignal
  /** Send the access token and retry once after refreshing it on 401. Default `true`. */
  auth?: boolean
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await fetchOk(path, options)
  return response.status === 204 ? (undefined as T) : ((await response.json()) as T)
}

/** Downloads a file; `fileName` is the server's suggestion. */
export async function apiDownload(path: string): Promise<{ blob: Blob; fileName: string | null }> {
  const response = await fetchOk(path, {})
  const encoded = /filename\*=UTF-8''([^;]+)/i.exec(response.headers.get('Content-Disposition') ?? '')?.[1]
  return { blob: await response.blob(), fileName: encoded ? decodeURIComponent(encoded) : null }
}

async function fetchOk(path: string, options: RequestOptions): Promise<Response> {
  const { method = 'GET', body, signal, auth = true } = options

  // FormData (file uploads) is sent as multipart; the browser sets the Content-Type with its boundary.
  const isForm = body instanceof FormData
  const send = () => {
    const headers: Record<string, string> = { Accept: 'application/json' }
    if (body !== undefined && !isForm) headers['Content-Type'] = 'application/json'
    if (auth && accessToken) headers.Authorization = `Bearer ${accessToken}`
    return fetch(`${API_BASE}${path}`, {
      method,
      headers,
      body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
      credentials: 'same-origin',
      signal,
    })
  }

  let response = await send()
  if (response.status === 401 && auth && refreshAccessToken && (await refreshAccessToken())) {
    response = await send()
  }

  if (!response.ok) {
    throw new ApiError(response.status, await readProblem(response))
  }
  return response
}

export function apiGet<T>(path: string, signal?: AbortSignal): Promise<T> {
  return apiRequest<T>(path, { signal })
}

async function readProblem(response: Response): Promise<ProblemDetails | null> {
  try {
    return (await response.json()) as ProblemDetails
  } catch {
    return null
  }
}
