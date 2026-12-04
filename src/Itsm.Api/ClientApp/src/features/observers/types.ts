// 백엔드 Features/Observers/ObserverDtos.cs와 짝.

export interface ObserverDto {
  userId: number
  name: string
  department: string
  addedAt: string
}

export interface AddObserverRequest {
  userId: number
}
