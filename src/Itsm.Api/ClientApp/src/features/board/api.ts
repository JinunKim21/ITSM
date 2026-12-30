import { keepPreviousData, useQuery } from "@tanstack/react-query"
import { apiFetch, buildQueryString } from "@/shared/api/client"
import { ticketKeys } from "@/shared/api/queryKeys"
import type { TicketListQuery, TicketListResponse } from "./types"

// 게시판 목록 — 백엔드 Features/Board/BoardController.cs와 짝.

/**
 * 목록 조건(필터·검색·정렬)만 쿼리 파라미터로 — 페이지·그룹 제외. 게시판 목록과 내보내기(features/export)가 같이 쓴다
 * (서버 Features/Board/TicketListQueryParams와 짝).
 */
export function ticketFilterParams(query: TicketListQuery) {
  return {
    status: query.status.join(","),
    systemId: query.systemIds.join(","),
    categoryId: query.categoryIds.join(","),
    assigneeId: query.assigneeId,
    requesterId: query.requesterId,
    observerId: query.observerId,
    pingPongOnly: query.pingPongOnly ? true : undefined,
    includeAllClosed: query.includeAllClosed ? true : undefined,
    slaState: query.slaState,
    search: query.search,
    sortBy: query.sortBy,
    sortDir: query.sortDir,
  }
}

export function listTickets(query: TicketListQuery): Promise<TicketListResponse> {
  const qs = buildQueryString({
    ...ticketFilterParams(query),
    groupBy: query.groupBy,
    ...(query.groupBy === "none"
      ? { page: query.page, pageSize: query.pageSize }
      : { groupSize: query.groupSize, groupLimits: serializeGroupLimits(query.groupLimits) }),
  })
  return apiFetch<TicketListResponse>(`/api/tickets${qs}`)
}

/** { Received: 30 } → "Received:30" (서버 BoardGrouping.TryParseLimits와 짝). 비어 있으면 보내지 않는다. */
function serializeGroupLimits(limits: Record<string, number>): string | undefined {
  const parts = Object.entries(limits).map(([key, n]) => `${key}:${n}`)
  return parts.length > 0 ? parts.join(",") : undefined
}

// 지금은 30초 폴링이지만, SignalR로 실시간 갱신을 붙일 때 이 훅 내부(refetchInterval →
// 소켓 이벤트 시 invalidateQueries)만 바꾸면 되도록 컴포넌트는 훅 인터페이스만 바라보게 한다.
export function useTicketsQuery(query: TicketListQuery) {
  return useQuery({
    queryKey: ticketKeys.list(query),
    queryFn: () => listTickets(query),
    placeholderData: keepPreviousData,
    refetchInterval: 30_000,
  })
}
