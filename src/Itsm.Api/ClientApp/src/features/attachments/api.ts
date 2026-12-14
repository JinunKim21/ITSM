import { useMutation, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import { applyTicketChange } from "@/shared/api/ticketCache"
import type { TicketDetailDto } from "@/features/tickets/types"

// 첨부파일 — 백엔드 Features/Attachments/AttachmentsController.cs와 짝.
// 파일을 고르면 바로 올린다("저장" 버튼과 별개). 서버가 돌려준 상세로 캐시를 바꾼다.
// 첨부는 티켓 버전을 바꾸지 않으므로 저장 전 편집(useTicketEdits)과 충돌하지 않는다.

export function uploadAttachments(ticketId: number, files: File[]): Promise<TicketDetailDto> {
  const form = new FormData()
  for (const file of files) form.append("files", file, file.name)
  return apiFetch<TicketDetailDto>(`/api/tickets/${ticketId}/attachments`, { method: "POST", body: form })
}

export function deleteAttachment(ticketId: number, attachmentId: number): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${ticketId}/attachments/${attachmentId}`, { method: "DELETE" })
}

/** 내려받기 링크(<a href download>) — 브라우저가 직접 받으므로 fetch를 거치지 않는다. */
export function attachmentDownloadUrl(ticketId: number, attachmentId: number): string {
  return `/api/tickets/${ticketId}/attachments/${attachmentId}/download`
}

export function useUploadAttachmentsMutation(ticketId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (files: File[]) => uploadAttachments(ticketId, files),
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
