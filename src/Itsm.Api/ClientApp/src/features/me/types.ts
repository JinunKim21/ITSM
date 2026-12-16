// 백엔드 Features/Me/MeController.cs의 MeDto와 짝.

export interface MeDto {
  id: number
  name: string
  email: string
  department: string
  /** 관리자 여부 — 헤더의 관리자 메뉴 표시용. 실제 권한 확인은 서버가 한다. */
  isAdmin: boolean
  /** 저장된 시간대(IANA, 예: "Asia/Seoul"). 한 번도 저장 안 됐으면 null. 알림 메일 시각에 쓰인다. */
  timeZone: string | null
  /** 저장된 언어("ko"/"en"). 아직 저장 전이면 null. 있으면 화면을 이 언어로 연다. */
  locale: string | null
}
