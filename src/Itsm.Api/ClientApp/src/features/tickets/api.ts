import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import { ticketKeys } from "@/shared/api/queryKeys"
import { applyTicketChange } from "@/shared/api/ticketCache"
import type { CreateTicketRequest, TicketDetailDto, UpdateTicketRequest } from "./types"

// 티켓 생성·수정·상세 — 백엔드 Features/Tickets/TicketsController.cs와 짝.

export function getTicket(id: number): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}`)
}

export function createTicket(body: CreateTicketRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets`, { method: "POST", body })
}

export function updateTicket(id: number, body: UpdateTicketRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}`, { method: "PATCH", body })
}

export function useTicketQuery(id: number | null) {
  return useQuery({
    queryKey: ticketKeys.detail(id ?? -1),
    queryFn: () => getTicket(id as number),
    enabled: id !== null,
  })
}

export function useUpdateTicketMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: UpdateTicketRequest) => updateTicket(id, body),
    onSuccess: (detail) => applyTicketChange(queryClient, id, detail),
  })
}

export function useCreateTicketMutation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: CreateTicketRequest) => createTicket(body),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
    },
  })
}
