// 백엔드 Features/Attachments/AttachmentDtos.cs와 짝.

export interface AttachmentDto {
  id: number
  name: string
  /** http/https 주소(서버가 검사한 값) */
  url: string
  addedById: number
  addedByName: string
  addedAt: string
  /** 현재 사용자가 지울 수 있는지(추가한 사람·담당자·관리자) */
  canDelete: boolean
}

export interface AddAttachmentRequest {
  url: string
  /** 비우면 서버가 주소에서 파일 이름을 찾는다 */
  name?: string
}
