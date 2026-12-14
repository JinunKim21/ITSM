// 백엔드 Features/Attachments/AttachmentDtos.cs와 짝.

export interface AttachmentDto {
  id: number
  fileName: string
  contentType: string
  sizeBytes: number
  uploadedById: number
  uploadedByName: string
  uploadedAt: string
  /** 현재 사용자가 지울 수 있는지(올린 사람·담당자·관리자) */
  canDelete: boolean
}
