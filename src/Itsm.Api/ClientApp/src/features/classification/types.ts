// 백엔드 Features/Classification/ClassificationDtos.cs와 짝.
// 티켓 분류 = 시스템(VTS/VKS, SAP …) + 카테고리(Data/Query, Bug/Error …). 목록은 관리자가 관리한다.

export interface ClassificationItemDto {
  id: number
  /** 관리자가 입력한 이름 그대로 표시한다(번역하지 않음). */
  name: string
  sortOrder: number
  /** false = "사용 안 함": 새 티켓·변경 때 고를 수 없고, 기존 티켓에는 그대로 보인다. */
  isActive: boolean
}

export interface ClassificationsDto {
  systems: ClassificationItemDto[]
  categories: ClassificationItemDto[]
}

/** 관리자 API 경로의 {kind}. */
export type ClassificationKind = "systems" | "categories"
