import { useEffect } from "react"
import { useQuery } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import type { MeDto } from "./types"

// 현재 로그인 사용자 — 백엔드 Features/Me/MeController.cs와 짝.
// 서버가 로그인(개발용 인증 또는 Entra 쿠키)에서 사용자를 찾는다.

export const meKeys = {
  me: ["me"] as const,
}

export function getMe(): Promise<MeDto> {
  return apiFetch<MeDto>(`/api/me`)
}

export function updateMyTimeZone(timeZone: string): Promise<void> {
  return apiFetch<void>(`/api/me/timezone`, { method: "PUT", body: { timeZone } })
}

export function useMeQuery() {
  return useQuery({
    queryKey: meKeys.me,
    queryFn: getMe,
    staleTime: Infinity,
  })
}

/** 이 PC(브라우저)의 시간대. 알 수 없으면 null. */
function browserTimeZone(): string | null {
  try {
    return Intl.DateTimeFormat().resolvedOptions().timeZone || null
  } catch {
    return null
  }
}

/**
 * 브라우저 시간대를 서버에 저장해 둔다 — 알림 메일 시각을 받는 사람 시간대로 쓰기 위해.
 * 화면을 열 때 한 번, 저장된 값과 다를 때만 보낸다(출장으로 PC 시간대가 바뀌면 다음 접속 때 따라감).
 * 실패해도 화면 동작과 무관하므로 조용히 넘긴다.
 */
export function useSyncMyTimeZone() {
  const me = useMeQuery().data
  useEffect(() => {
    if (!me) return
    const tz = browserTimeZone()
    if (tz && tz !== me.timeZone) void updateMyTimeZone(tz).catch(() => {})
  }, [me])
}
