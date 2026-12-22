import { ticketFilterParams } from "@/features/board/api"
import type { TicketListQuery } from "@/features/board/types"
import { apiDownload, buildQueryString } from "@/shared/api/client"

// 내보내기 — 백엔드 Features/Export/ExportController.cs와 짝.
// Power BI 연동은 하지 않기로 했다(2026-12-22) — 내보낸 Excel/CSV를 Power BI로 가져와 쓴다.

export type ExportFormat = "xlsx" | "csv"

/** 게시판에서 지금 보이는 조건(탭·필터·검색·정렬) 그대로, 페이지·"더 보기" 제한 없이 전부. */
export function exportTickets(format: ExportFormat, query: TicketListQuery): Promise<void> {
  const qs = buildQueryString({ format, ...ticketFilterParams(query) })
  return apiDownload(`/api/tickets/export${qs}`, `ITSM-tickets.${format}`)
}

/** 게시판에서 선택한 티켓만. 순서는 지금 정렬 기준. */
export function exportSelectedTickets(format: ExportFormat, ids: number[], query: TicketListQuery): Promise<void> {
  const qs = buildQueryString({ format, ids: ids.join(","), sortBy: query.sortBy, sortDir: query.sortDir })
  return apiDownload(`/api/tickets/export${qs}`, `ITSM-tickets.${format}`)
}
