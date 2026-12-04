import { useMutation, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import { applyTicketChange } from "@/shared/api/ticketCache"
import type { TicketDetailDto } from "@/features/tickets/types"
import type { AddAssigneeRequest } from "./types"

// 담당자 — 백엔드 Features/Assignees/AssigneesController.cs와 짝.

export function addAssignee(id: number, body: AddAssigneeRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}/assignees`, { method: "POST", body })
}

export function removeAssignee(id: number, userId: number): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}/assignees/${userId}`, { method: "DELETE" })
}

export function useAddAssigneeMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: AddAssigneeRequest) => addAssignee(id, body),
    onSuccess: (detail) => applyTicketChange(queryClient, id, detail),
  })
}

export function useRemoveAssigneeMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (userId: number) => removeAssignee(id, userId),
    onSuccess: (detail) => applyTicketChange(queryClient, id, detail),
  })
}
