// Cliente HTTP da API. Centraliza: URL base, token JWT, leitura de erros (ProblemDetails) e sessão expirada.

const API_URL = (import.meta.env.VITE_API_URL ?? '').replace(/\/$/, '')

interface ProblemDetails {
  title?: string
  detail?: string
  status?: number
  traceId?: string
  errors?: Record<string, string[]>
}

const DEFAULT_MESSAGES: Record<number, string> = {
  0: 'Não foi possível falar com o servidor. Verifique sua conexão e tente novamente.',
  401: 'Faça login para continuar.',
  403: 'Você não tem permissão para fazer isso.',
  404: 'Não encontramos o que você procurou.',
  429: 'Muitas tentativas em pouco tempo. Aguarde um minuto e tente novamente.',
  500: 'Erro inesperado no servidor. Tente novamente.',
}

export class ApiError extends Error {
  readonly status: number
  readonly title: string
  /** Erros por campo, com o nome do campo igual ao usado nos formulários (camelCase). */
  readonly fieldErrors: Record<string, string>
  readonly traceId?: string

  constructor(status: number, title: string, message: string, fieldErrors: Record<string, string> = {}, traceId?: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.title = title
    this.fieldErrors = fieldErrors
    this.traceId = traceId
  }

  static fromProblem(status: number, problem: ProblemDetails | null): ApiError {
    const fieldErrors: Record<string, string> = {}
    for (const [key, messages] of Object.entries(problem?.errors ?? {})) {
      const field = normalizeFieldName(key)
      if (messages.length > 0 && !(field in fieldErrors)) {
        fieldErrors[field] = messages[0]
      }
    }

    const firstFieldMessage = Object.values(fieldErrors)[0]
    const message =
      problem?.detail ?? firstFieldMessage ?? DEFAULT_MESSAGES[status] ?? DEFAULT_MESSAGES[status >= 500 ? 500 : 0]

    return new ApiError(status, problem?.title ?? 'Erro', message, fieldErrors, problem?.traceId)
  }
}

/** "CustomerPhone", "$.customerPhone" e "items[0].quantity" viram "customerPhone" e "items". */
export function normalizeFieldName(key: string): string {
  const first = key.replace(/^\$\./, '').split('.')[0].replace(/\[\d+\]$/, '')
  return first.charAt(0).toLowerCase() + first.slice(1)
}

let tokenProvider: () => string | null = () => null
let unauthorizedHandler: () => void = () => {}

/** Chamado pelo AuthProvider para o cliente saber o token atual e o que fazer quando a sessão expira. */
export function configureApiClient(options: { getToken: () => string | null; onUnauthorized: () => void }) {
  tokenProvider = options.getToken
  unauthorizedHandler = options.onUnauthorized
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE'
  body?: unknown
  signal?: AbortSignal
}

export async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json' }
  if (options.body !== undefined) {
    headers['Content-Type'] = 'application/json'
  }

  const token = tokenProvider()
  if (token) {
    headers.Authorization = `Bearer ${token}`
  }

  let response: Response
  try {
    response = await fetch(`${API_URL}${path}`, {
      method: options.method ?? 'GET',
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      signal: options.signal,
    })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') {
      throw error
    }
    throw new ApiError(0, 'Sem conexão', DEFAULT_MESSAGES[0])
  }

  if (response.status === 204) {
    return undefined as T
  }

  const isJson = response.headers.get('content-type')?.includes('json') ?? false
  const data: unknown = isJson ? await response.json().catch(() => null) : null

  if (!response.ok) {
    if (response.status === 401 && token) {
      unauthorizedHandler()
    }
    throw ApiError.fromProblem(response.status, data as ProblemDetails | null)
  }

  return data as T
}

export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) return error.message
  if (error instanceof Error) return error.message
  return DEFAULT_MESSAGES[500]
}
