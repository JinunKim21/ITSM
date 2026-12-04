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

export interface CreateCommentRequest {
  authorId: number
  body: string
  isInternal: boolean
  mentionedUserIds?: number[]
}
