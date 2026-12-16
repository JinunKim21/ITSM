// 공용 fetch 래퍼. 전부 상대경로("/api/...")로 호출한다.
// - dev: vite.config.ts의 /api 프록시가 dotnet run(기본 5012)으로 전달.
// - prod: 같은 Kestrel 오리진에서 wwwroot로 서빙되므로 프록시가 필요 없음 (Phase 5).
//
// TanStack Query 훅에서 이 함수들을 감싸 쓰기 때문에, 폴링 → SignalR 전환 시에도
// 이 레이어(api/*.ts)는 그대로 두고 훅 내부 구현만 바꾸면 되도록 분리해뒀다.

import { getLanguage, t } from "@/shared/i18n"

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

// 로그인: 서버가 Entra 로그인을 처리하고 HttpOnly 쿠키를 준다(브라우저는 토큰을 들지 않음).
// API가 401이면 /api/auth/login으로 이동했다가 로그인 후 지금 보던 주소로 돌아온다.
// 로그인했는데도 계속 401이면(서버 설정 문제 등) 무한 왕복하지 않도록 30초 안에 두 번째는 이동하지 않고 에러로 둔다.
const LOGIN_REDIRECT_KEY = "itsm.loginRedirectAt"
let redirecting = false

function redirectToLogin(): boolean {
  if (redirecting) return true
  const last = Number(sessionStorage.getItem(LOGIN_REDIRECT_KEY) ?? 0)
  if (Date.now() - last < 30_000) return false

  redirecting = true
  sessionStorage.setItem(LOGIN_REDIRECT_KEY, String(Date.now()))
  const returnUrl = window.location.pathname + window.location.search
  window.location.assign(`/api/auth/login?returnUrl=${encodeURIComponent(returnUrl)}`)
  return true
}

/** 로그아웃: 쿠키를 지우고 Entra에서도 로그아웃한다. 서버가 리디렉션하므로 fetch가 아니라 폼 POST로 이동한다. */
export function logout() {
  const form = document.createElement("form")
  form.method = "POST"
  form.action = "/api/auth/logout"
  document.body.appendChild(form)
  form.submit()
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
      // 서버가 오류 메시지 등을 화면 언어로 돌려주도록(다국어)
      "Accept-Language": getLanguage(),
      ...(body !== undefined && !isForm ? { "Content-Type": "application/json" } : {}),
      ...headers,
    },
    body: isForm ? body : body !== undefined ? JSON.stringify(body) : undefined,
  })

  if (res.status === 401 && redirectToLogin()) {
    // 페이지가 로그인 화면으로 넘어가는 중 — 화면에 에러를 띄우지 않도록 끝나지 않는 Promise로 둔다.
    return new Promise<T>(() => {})
  }

  if (!res.ok) {
    const parsed = await parseBody(res)
    throw new ApiError(res.status, extractMessage(parsed, t("common.requestFailed", { status: res.status })), parsed)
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
