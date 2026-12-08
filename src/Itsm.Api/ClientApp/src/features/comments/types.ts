// 백엔드 Features/Comments/CommentDtos.cs와 짝.

export interface CommentDto {
  id: number
  ticketId: number
  authorId: number
  authorName: string
  body: string
  isInternal: boolean
  createdAt: string
  mentionedUserIds: number[]
}

/** 작성자는 보내지 않는다 — 서버가 현재 로그인 사용자로 정한다. */
export interface CreateCommentRequest {
  body: string
  isInternal: boolean
  mentionedUserIds?: number[]
}
