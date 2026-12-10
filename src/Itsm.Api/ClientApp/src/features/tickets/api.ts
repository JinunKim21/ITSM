import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import { ticketKeys } from "@/shared/api/queryKeys"
import { applyTicketChange } from "@/shared/api/ticketCache"
import { ifMatch } from "@/shared/api/versionConflict"
import type { CreateTicketRequest, TicketDetailDto, UpdateTicketRequest } from "./types"

// 티켓 생성·수정·상세 — 백엔드 Features/Tickets/TicketsController.cs와 짝.

export function getTicket(id: number): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}`)
}

export function createTicket(body: CreateTicketRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets`, { method: "POST", body })
}

/**
 * @param version 사용자가 보고 있던 티켓 버전(If-Match). 그 사이 다른 사람이 바꿨으면 409 VersionConflict.
 *   생략하면 검사 없이 처리된다 — 화면에서 부르는 곳은 항상 넘길 것.
 */
export function updateTicket(id: number, body: UpdateTicketRequest, version?: string): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}`, { method: "PATCH", body, headers: ifMatch(version) })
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
    mutationFn: ({ body, version }: { body: UpdateTicketRequest; version: string }) => updateTicket(id, body, version),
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
