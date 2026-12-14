// 공용 fetch 래퍼. 전부 상대경로("/api/...")로 호출한다.
// - dev: vite.config.ts의 /api 프록시가 dotnet run(기본 5012)으로 전달.
// - prod: 같은 Kestrel 오리진에서 wwwroot로 서빙되므로 프록시가 필요 없음 (Phase 5).
//
// TanStack Query 훅에서 이 함수들을 감싸 쓰기 때문에, 폴링 → SignalR 전환 시에도
// 이 레이어(api/*.ts)는 그대로 두고 훅 내부 구현만 바꾸면 되도록 분리해뒀다.

export class ApiError extends Error {
  status: number
  body: unknown

  constructor(status: number, message: string, body: unknown) {
    super(message)
    this.name = "ApiError"
    this.status = status
    this.body = body
  }
}

async function parseBody(res: Response): Promise<unknown> {
  const text = await res.text()
  if (!text) return null
  try {
    return JSON.parse(text)
  } catch {
    return text
  }
}

function extractMessage(body: unknown, fallback: string): string {
  if (body && typeof body === "object" && "message" in body) {
    const message = (body as { message?: unknown }).message
    if (typeof message === "string" && message.length > 0) return message
  }
  return fallback
}

export interface ApiFetchOptions extends Omit<RequestInit, "body"> {
  body?: unknown
}

export async function apiFetch<T>(path: string, options: ApiFetchOptions = {}): Promise<T> {
  const { body, headers, ...rest } = options
  // FormData(파일 업로드)는 그대로 보낸다 — Content-Type(multipart boundary 포함)은 브라우저가 정한다.
  const isForm = body instanceof FormData

  const res = await fetch(path, {
    ...rest,
    headers: {
      ...(body !== undefined && !isForm ? { "Content-Type": "application/json" } : {}),
      ...headers,
    },
    body: isForm ? body : body !== undefined ? JSON.stringify(body) : undefined,
  })

  if (!res.ok) {
    const parsed = await parseBody(res)
    throw new ApiError(res.status, extractMessage(parsed, `요청이 실패했습니다 (HTTP ${res.status})`), parsed)
  }

  if (res.status === 204) {
    return undefined as T
  }

  return (await parseBody(res)) as T
}

export function buildQueryString(params: Record<string, string | number | boolean | null | undefined>): string {
  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value === null || value === undefined || value === "") continue
    search.set(key, String(value))
  }
  const qs = search.toString()
  return qs ? `?${qs}` : ""
}
