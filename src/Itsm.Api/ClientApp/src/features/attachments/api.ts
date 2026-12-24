import { useMutation, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import { applyTicketChange } from "@/shared/api/ticketCache"
import type { TicketDetailDto } from "@/features/tickets/types"
import type { AddAttachmentRequest } from "./types"

// 첨부 링크 — 백엔드 Features/Attachments/AttachmentsController.cs와 짝.
// 추가하면 바로 저장된다("저장" 버튼과 별개). 서버가 돌려준 상세로 캐시를 바꾼다.
// 첨부는 티켓 버전을 바꾸지 않으므로 저장 전 편집(useTicketEdits)과 충돌하지 않는다.

export function addAttachment(ticketId: number, request: AddAttachmentRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${ticketId}/attachments`, { method: "POST", body: request })
}

export function deleteAttachment(ticketId: number, attachmentId: number): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${ticketId}/attachments/${attachmentId}`, { method: "DELETE" })
}

export function useAddAttachmentMutation(ticketId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: AddAttachmentRequest) => addAttachment(ticketId, request),
    onSuccess: (detail) => applyTicketChange(queryClient, ticketId, detail),
  })
}

export function useDeleteAttachmentMutation(ticketId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (attachmentId: number) => deleteAttachment(ticketId, attachmentId),
    onSuccess: (detail) => applyTicketChange(queryClient, ticketId, detail),
  })
}
