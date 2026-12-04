import { useMutation, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import { applyTicketChange } from "@/shared/api/ticketCache"
import type { TicketDetailDto } from "@/features/tickets/types"
import type { UpdateTicketStatusRequest } from "./types"

// 상태 전이 + 핑퐁 — 백엔드 Features/StatusWorkflow/StatusController.cs와 짝.

export function updateTicketStatus(id: number, body: UpdateTicketStatusRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}/status`, { method: "PATCH", body })
}

export function useUpdateTicketStatusMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: UpdateTicketStatusRequest) => updateTicketStatus(id, body),
    onSuccess: (detail) => applyTicketChange(queryClient, id, detail),
  })
}
