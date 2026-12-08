// 백엔드 Features/SavedViews/SavedViewDtos.cs와 짝.

export interface SavedViewDto {
  id: number
  name: string
  ownerUserId: number
  filtersJson: string
  createdAt: string
}

/** 소유자는 보내지 않는다 — 서버가 현재 로그인 사용자로 정한다. */
export interface CreateSavedViewRequest {
  name: string
  filtersJson: string
}
