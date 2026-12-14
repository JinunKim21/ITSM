// 백엔드 Features/Me/MeController.cs의 MeDto와 짝.

export interface MeDto {
  id: number
  name: string
  email: string
  department: string
  /** 관리자 여부 — 헤더의 관리자 메뉴 표시용. 실제 권한 확인은 서버가 한다. */
  isAdmin: boolean
}
