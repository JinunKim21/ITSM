// 화면 오류를 서버 로그로 보낸다(백엔드 Features/ClientErrors). 사용자가 말해 주지 않아도 원인을 찾을 수 있게.
// apiFetch를 쓰지 않는다: 오류 보고가 실패하거나 401이어도 로그인 이동·토스트 같은 다른 일이 생기면 안 되므로.

import { ApiError } from "@/shared/api/client"

/** 같은 오류가 반복돼도 서버에 계속 보내지 않도록 화면을 새로 열 때까지 이만큼만. */
const MAX_REPORTS = 10
const reported = new Set<string>()

/** 사용자에게 보여 줄 오류 번호. 서버 로그에도 같은 번호로 남는다. (http 주소에서는 crypto.randomUUID를 쓸 수 없음) */
export function newErrorId(): string {
  const bytes = crypto.getRandomValues(new Uint8Array(4))
  return Array.from(bytes, (b) => b.toString(16).padStart(2, "0")).join("").toUpperCase()
}

export function reportError(error: unknown, errorId = newErrorId(), componentStack?: string | null) {
  const message = error instanceof Error ? `${error.name}: ${error.message}` : String(error)
  // ErrorBoundary가 받은 오류는 번호가 화면에 보이므로 항상 보내고, 그 밖의 같은 오류는 한 번만.
  if (!componentStack && reported.has(message)) return
  if (reported.size >= MAX_REPORTS) return
  reported.add(componentStack ? errorId : message)

  void fetch("/api/client-errors", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    keepalive: true, // 바로 새로고침해도 전송되게
    body: JSON.stringify({
      errorId,
      message: message.slice(0, 500),
      stack: error instanceof Error ? error.stack?.slice(0, 4000) : undefined,
      componentStack: componentStack?.trim().slice(0, 2000),
      path: window.location.pathname,
    }),
  }).catch(() => {})
}

/** ErrorBoundary가 받지 못하는 오류(버튼 클릭 처리, 비동기 작업)도 보고한다. main.tsx에서 한 번만 부른다. */
export function installGlobalErrorReporting() {
  // error가 없는 이벤트(ResizeObserver 알림, 다른 사이트 스크립트)는 쓸모가 없어 뺀다.
  window.addEventListener("error", (e) => {
    if (e.error instanceof Error) reportError(e.error)
  })
  // API 오류(서버 로그에 이미 있음)·네트워크 끊김·취소는 화면 버그가 아니다.
  window.addEventListener("unhandledrejection", (e) => {
    const reason: unknown = e.reason
    if (!(reason instanceof Error) || reason instanceof ApiError) return
    if (reason.name === "AbortError" || /failed to fetch|networkerror|load failed/i.test(reason.message)) return
    reportError(reason)
  })
}
