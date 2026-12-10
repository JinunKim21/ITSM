import { ApiError } from "./client"

// 티켓 동시 수정 충돌 — 백엔드 Shared/TicketVersion.cs, Shared/ConcurrencyConflictFilter.cs와 짝.
//
// 흐름: 상세 응답의 `version`을 수정 요청 때 If-Match 헤더로 그대로 돌려보낸다.
// 그 사이 다른 사람이 티켓을 바꿨으면 서버가 409 { code: "VersionConflict", message }로 거절하고,
// 화면은 "다른 사용자가 먼저 수정했다"는 안내만 띄운 뒤 상세를 다시 불러온다.
// 같은 409라도 업무 규칙 위반(예: 담당자를 참조자로 추가)은 code가 없으니 이 함수로 구분한다.

/** If-Match 헤더. version이 없으면 빈 객체(검사 없이 요청 — 서버가 허용). */
export function ifMatch(version: string | undefined): Record<string, string> {
  return version ? { "If-Match": `"${version}"` } : {}
}

/** 버전 충돌 409인지. */
export function isVersionConflict(err: unknown): boolean {
  if (!(err instanceof ApiError) || err.status !== 409) return false
  const body = err.body as { code?: unknown } | null
  return body?.code === "VersionConflict"
}
