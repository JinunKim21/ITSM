import { useMutation, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import { ticketKeys } from "@/shared/api/queryKeys"
import type { CommentDto, CreateCommentRequest } from "./types"

// 댓글 — 백엔드 Features/Comments/CommentsController.cs와 짝.

export function listComments(ticketId: number): Promise<CommentDto[]> {
  return apiFetch<CommentDto[]>(`/api/tickets/${ticketId}/comments`)
}

export function createComment(ticketId: number, body: CreateCommentRequest): Promise<CommentDto> {
  return apiFetch<CommentDto>(`/api/tickets/${ticketId}/comments`, { method: "POST", body })
}

export function useCreateCommentMutation(ticketId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: CreateCommentRequest) => createComment(ticketId, body),
    onSuccess: () => {
      // 댓글은 TicketDetailDto.timeline에 병합되어 내려오므로 상세를 다시 받아온다.
      void queryClient.invalidateQueries({ queryKey: ticketKeys.detail(ticketId) })
    },
  })
}
