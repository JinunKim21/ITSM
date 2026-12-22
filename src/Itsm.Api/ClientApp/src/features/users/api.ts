import { keepPreviousData, useQuery, type QueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import type { PickedUser, UserSearchItemDto, UserSummaryDto } from "./types"

// 사람 검색 — 백엔드 Features/Users/UserSearchController.cs와 짝.
// 서버가 회사 디렉터리(Microsoft Graph)에서 이름으로 찾고, 디렉터리 설정이 없으면 ITSM에 이미 있는 사용자에서 찾는다.

/** 입력이 이만큼 멈추면 검색한다(글자마다 서버를 부르지 않게). */
export const USER_SEARCH_DEBOUNCE_MS = 250

export const userKeys = {
  search: (q: string) => ["users", "search", q] as const,
  searchAll: ["users", "search"] as const,
}

export function searchUsers(q: string): Promise<UserSearchItemDto[]> {
  return apiFetch<UserSearchItemDto[]>(`/api/users/search?q=${encodeURIComponent(q)}`)
}

/** 디렉터리에서 고른 사람을 ITSM 사용자로(없으면 만들고) 받아 온다. */
export function ensureDirectoryUser(entraObjectId: string): Promise<UserSummaryDto> {
  return apiFetch<UserSummaryDto>(`/api/users/directory/${encodeURIComponent(entraObjectId)}`, { method: "POST" })
}

export function useUserSearchQuery(q: string) {
  return useQuery({
    queryKey: userKeys.search(q),
    queryFn: () => searchUsers(q),
    enabled: q.length > 0,
    staleTime: 60_000,
    // 글자를 더 칠 때 목록이 깜빡이며 비지 않게 이전 결과를 유지
    placeholderData: keepPreviousData,
  })
}

/**
 * 검색 결과 한 줄을 ITSM 사용자로 바꾼다. 아직 ITSM에 없는 사람(userId 없음)이면 서버에 만들게 한다
 * (POST /api/users/directory/{oid} — 이름·부서는 디렉터리 값). 실패하면 ApiError를 던진다.
 */
export async function toPickedUser(r: UserSearchItemDto, queryClient: QueryClient): Promise<PickedUser> {
  if (r.userId !== null) return { id: r.userId, name: r.name, department: r.department }
  const created = await ensureDirectoryUser(r.entraObjectId!)
  // 이제 ITSM 사용자이므로 다음 검색엔 id가 붙어 나오게
  void queryClient.invalidateQueries({ queryKey: userKeys.searchAll })
  return { id: created.id, name: created.name, department: created.department }
}
