// 백엔드 Features/Assignees/AssigneeDtos.cs와 짝.

export interface AssigneeDto {
  userId: number
  name: string
  department: string
  isPrimary: boolean
  assignedAt: string
}

export interface AddAssigneeRequest {
  userId: number
  isPrimary: boolean
}
