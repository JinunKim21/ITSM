// 백엔드 Features/SavedViews/SavedViewDtos.cs와 짝.

export interface SavedViewDto {
  id: number
  name: string
  ownerUserId: number
  filtersJson: string
  createdAt: string
}

export interface CreateSavedViewRequest {
  name: string
  ownerUserId: number
  filtersJson: string
}
