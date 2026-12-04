import { useMutation, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import { applyTicketChange } from "@/shared/api/ticketCache"
import type { TicketDetailDto } from "@/features/tickets/types"
import type { AddObserverRequest } from "./types"

// 참조자 — 백엔드 Features/Observers/ObserversController.cs와 짝.

export function addObserver(id: number, body: AddObserverRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}/observers`, { method: "POST", body })
}

export function removeObserver(id: number, userId: number): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}/observers/${userId}`, { method: "DELETE" })
}

export function useAddObserverMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: AddObserverRequest) => addObserver(id, body),
    onSuccess: (detail) => applyTicketChange(queryClient, id, detail),
  })
}

export function useRemoveObserverMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (userId: number) => removeObserver(id, userId),
    onSuccess: (detail) => applyTicketChange(queryClient, id, detail),
  })
}
