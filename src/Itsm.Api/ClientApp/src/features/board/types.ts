import type { AssigneeDto } from "@/features/assignees/types"
import type { PingPongReason, TicketPriority, TicketStatus, TicketType } from "@/shared/api/types"

// 백엔드 Features/Board/BoardDtos.cs, TicketListQuery.cs와 짝.

export interface TicketListItemDto {
  id: number
  ticketNumber: string
  title: string
  type: TicketType
  priority: TicketPriority
  status: TicketStatus
  pingPongReason: PingPongReason | null
  requesterId: number
  requesterName: string
  primaryAssignee: AssigneeDto | null
  assigneeCount: number
  createdAt: string
  updatedAt: string
  resolvedAt: string | null
  isSlaPaused: boolean
  isOverdue: boolean
}

export interface TicketGroupDto {
  key: string
  label: string
  count: number
  items: TicketListItemDto[]
}

export interface TicketListResponse {
  groups: TicketGroupDto[]
  totalCount: number
}

// ---- 목록 조회 쿼리 파라미터 (프론트 상태 표현용) ----
export type GroupByOption = "none" | "status" | "priority" | "type" | "assignee"
export type SortByOption = "updatedAt" | "createdAt" | "priority" | "status" | "ticketNumber"
export type SortDirOption = "asc" | "desc"
export type SlaStateOption = "overdue" | null

export interface TicketListQuery {
  status: TicketStatus[]
  priority: TicketPriority[]
  type: TicketType[]
  assigneeId: number | null
  observerId: number | null
  pingPongOnly: boolean
  slaState: SlaStateOption
  search: string
  groupBy: GroupByOption
  sortBy: SortByOption
  sortDir: SortDirOption
  page: number
  pageSize: number
}
