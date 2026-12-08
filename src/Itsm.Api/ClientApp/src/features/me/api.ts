import { useQuery } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import type { MeDto } from "./types"

// 현재 로그인 사용자 — 백엔드 Features/Me/MeController.cs와 짝.
// 지금은 서버의 개발용 인증(appsettings.Development.json의 DevAuth:UserEmail)이 정한 사용자이고,
// Entra ID를 붙이면 서버가 토큰에서 사용자를 찾으므로 이 코드는 그대로 쓴다.

export const meKeys = {
  me: ["me"] as const,
}

export function getMe(): Promise<MeDto> {
  return apiFetch<MeDto>(`/api/me`)
}

export function useMeQuery() {
  return useQuery({
    queryKey: meKeys.me,
    queryFn: getMe,
    staleTime: Infinity,
  })
}
