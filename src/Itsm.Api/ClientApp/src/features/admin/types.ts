// 백엔드 Features/Admin/AdminDtos.cs와 짝.

export interface SlaPolicyDto {
  id: number
  categoryId: number
  categoryName: string
  /** 사용 안 함 카테고리여도 그 카테고리의 기존 티켓에는 계속 적용되므로 목록에 남는다. */
  categoryIsActive: boolean
  /** 해결 목표 시간 — 정지 시간을 뺀 경과 시간이 이를 넘으면 "SLA 초과". */
  resolutionHours: number
  /** 해결됨 이후 이 일수가 지나면 자동 종료. */
  autoCloseDaysAfterResolved: number
}

export interface UpdateSlaPolicyRequest {
  resolutionHours: number
  autoCloseDaysAfterResolved: number
}

export interface HolidayDto {
  /** 관리자가 추가한 휴일의 id. 기본 공휴일은 null(삭제할 수 없음). */
  id: number | null
  /** 한국 날짜 "yyyy-MM-dd". */
  date: string
  name: string
}

export interface AppSettingDto {
  key: string
  label: string
  description: string
  unit: string
  value: number
  defaultValue: number
  min: number
  max: number
  /** 관리자가 바꾼 적 없으면(기본값 사용 중) null. */
  updatedAt: string | null
  updatedByName: string | null
}

export interface AdminUserDto {
  id: number
  name: string
  email: string
  department: string
  isAdmin: boolean
}

export type SettingChangeCategory = "SlaPolicy" | "AppSetting" | "UserAdmin" | "TicketSystem" | "TicketCategory" | "Holiday"

export interface SettingChangeLogDto {
  id: number
  category: SettingChangeCategory
  /**
   * SlaPolicy: "{카테고리명}/Urgent"(2026-12-21 전 기록은 "Hardware/Urgent" 같은 옛 유형), AppSetting: 설정 키,
   * UserAdmin: 사용자 이메일, TicketSystem/TicketCategory: 이름(순서 변경은 "*"), Holiday: 날짜(yyyy-MM-dd).
   */
  target: string
  field: string
  oldValue: string | null
  newValue: string | null
  changedById: number
  changedByName: string
  changedAt: string
}
