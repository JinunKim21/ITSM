// 백엔드 Features/Users/UserDirectoryService.cs의 DTO와 짝.

/** 사람 검색 결과 한 줄. userId가 없으면 회사 디렉터리에만 있는 사람(고를 때 ITSM 사용자로 만든다). */
export interface UserSearchItemDto {
  userId: number | null
  entraObjectId: string | null
  name: string
  email: string
  department: string
  jobTitle: string | null
}

/** ITSM 사용자 요약 — 고른 사람. */
export interface UserSummaryDto {
  id: number
  name: string
  email: string
  department: string
}

/** 고른 사람 — 항상 ITSM 사용자 id가 있다(디렉터리에서 고르면 서버가 먼저 만든다). */
export interface PickedUser {
  id: number
  name: string
  department: string
}
