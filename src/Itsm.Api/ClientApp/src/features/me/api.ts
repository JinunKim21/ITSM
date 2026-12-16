import { useEffect } from "react"
import { useQuery, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import { getLanguage, isLanguage, setLanguage, type Language } from "@/shared/i18n"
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

export function updateMyLocale(locale: Language): Promise<void> {
  return apiFetch<void>(`/api/me/locale`, { method: "PUT", body: { locale } })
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
  const queryClient = useQueryClient()
  useEffect(() => {
    if (!me) return
    const tz = browserTimeZone()
    if (tz && tz !== me.timeZone) {
      void updateMyTimeZone(tz)
        .then(() => queryClient.setQueryData<MeDto>(meKeys.me, (old) => old && { ...old, timeZone: tz }))
        .catch(() => {})
    }
  }, [me, queryClient])
}

/**
 * 화면 언어를 서버에 저장된 언어와 맞춘다.
 * - 서버에 언어가 있으면(다른 PC에서 골랐어도) 그 언어로 연다.
 * - 아직 없으면 지금 언어(브라우저 언어로 정해진 것)를 저장해 둔다 — 알림 메일 언어에 쓰인다.
 */
export function useSyncMyLanguage() {
  const me = useMeQuery().data
  const queryClient = useQueryClient()
  useEffect(() => {
    if (!me) return
    if (isLanguage(me.locale)) {
      if (me.locale !== getLanguage()) setLanguage(me.locale)
      return
    }
    const current = getLanguage()
    void updateMyLocale(current)
      .then(() => queryClient.setQueryData<MeDto>(meKeys.me, (old) => old && { ...old, locale: current }))
      .catch(() => {})
  }, [me, queryClient])
}

/** 사용자가 언어를 고를 때 — 화면을 바꾸고 서버에도 저장한다(다른 PC·알림 메일에도 적용). */
export function useChangeLanguage() {
  const queryClient = useQueryClient()
  return (lng: Language) => {
    // 서버 응답을 기다리지 않고 캐시부터 바꿔야 useSyncMyLanguage가 예전 언어로 되돌리지 않는다.
    queryClient.setQueryData<MeDto>(meKeys.me, (old) => old && { ...old, locale: lng })
    setLanguage(lng)
    void updateMyLocale(lng).catch(() => {})
  }
}
