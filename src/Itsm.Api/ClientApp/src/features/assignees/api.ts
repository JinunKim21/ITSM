import { apiFetch } from "@/shared/api/client"
import type { TicketDetailDto } from "@/features/tickets/types"
import type { AddAssigneeRequest } from "./types"

// 담당자 한 명 추가 — 백엔드 Features/Assignees/AssigneesController.cs와 짝. 게시판 일괄 지정(BulkActionBar)만 쓴다.
// 상세 모달의 담당자·참조자 변경은 "저장"(PATCH /api/tickets/{id}, features/tickets/api.ts)으로 보낸다.

export function addAssignee(id: number, body: AddAssigneeRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}/assignees`, { method: "POST", body })
}
