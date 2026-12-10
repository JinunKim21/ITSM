import { useMutation, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import { applyTicketChange } from "@/shared/api/ticketCache"
import { ifMatch } from "@/shared/api/versionConflict"
import type { TicketDetailDto } from "@/features/tickets/types"
import type { UpdateTicketStatusRequest } from "./types"

// 상태 전이 + 핑퐁 — 백엔드 Features/StatusWorkflow/StatusController.cs와 짝.

/**
 * @param version 사용자가 보고 있던 티켓 버전(If-Match). 그 사이 다른 사람이 바꿨으면 409 VersionConflict.
 *   생략하면 검사 없이 처리된다 — 화면에서 부르는 곳은 항상 넘길 것.
 */
export function updateTicketStatus(id: number, body: UpdateTicketStatusRequest, version?: string): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}/status`, { method: "PATCH", body, headers: ifMatch(version) })
}

export interface UpdateStatusVariables {
  body: UpdateTicketStatusRequest
  /** 사용자가 보고 있던 티켓 버전(ticket.version) */
  version: string
}

export function useUpdateTicketStatusMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ body, version }: UpdateStatusVariables) => updateTicketStatus(id, body, version),
    onSuccess: (detail) => applyTicketChange(queryClient, id, detail),
  })
}
