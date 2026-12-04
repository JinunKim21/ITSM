// 백엔드 Contracts/*.cs, TicketsController.cs 기준으로 그대로 맞춘 타입.
// enum은 JsonStringEnumConverter 등록에 따라 전부 문자열로 직렬화된다 (Program.cs 참고).

export type TicketType = "Hardware" | "Account" | "Software" | "Network"
export type TicketPriority = "Normal" | "Urgent"
export type TicketStatus =
  | "Received"
  | "Triage"
  | "InProgress"
  | "Resolved"
  | "Reopened"
  | "Closed"
export type PingPongReason = "UserReply" | "VendorCheck" | "ConditionChange" | "Question"

export interface AssigneeDto {
  userId: number
  name: string
  department: string
  isPrimary: boolean
  assignedAt: string
}

export type ObserverRole = "Cc" | "Supervisor"

export interface ObserverDto {
  userId: number
  name: string
  department: string
  role: ObserverRole
  addedAt: string
}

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

export interface TicketTimelineEntryDto {
  kind: "Comment" | "StatusChange"
  createdAt: string

  // kind === "Comment"
  commentId?: number
  authorId?: number
  authorName?: string
  body?: string
  isInternal?: boolean
  mentionedUserIds?: number[]

  // kind === "StatusChange"
  statusEventId?: number
  fromStatus?: TicketStatus | null
  toStatus?: TicketStatus
  pingPongReason?: PingPongReason | null
  isSlaPauseEvent?: boolean
  changedById?: number
  changedByName?: string
  reason?: string
}

export interface TicketDetailDto {
  id: number
  ticketNumber: string
  title: string
  description: string
  requesterId: number
  requesterName: string
  type: TicketType
  priority: TicketPriority
  status: TicketStatus
  pingPongReason: PingPongReason | null
  createdAt: string
  updatedAt: string
  resolvedAt: string | null
  closedAt: string | null
  duplicateOfTicketId: number | null
  assignees: AssigneeDto[]
  observers: ObserverDto[]
  isSlaPaused: boolean
  isOverdue: boolean
  pausedDurationMinutes: number
  timeline: TicketTimelineEntryDto[]
}

export interface CommentDto {
  id: number
  ticketId: number
  authorId: number
  authorName: string
  body: string
  isInternal: boolean
  createdAt: string
  mentionedUserIds: number[]
}

export interface CreateTicketRequest {
  title: string
  description: string
  requesterId: number
  type: TicketType
  priority: TicketPriority
  createdByUserId?: number
  observers?: AddObserverRequest[]
}

export interface UpdateTicketRequest {
  title?: string
  description?: string
  type?: TicketType
  priority?: TicketPriority
  duplicateOfTicketId?: number
}

export interface UpdateTicketStatusRequest {
  status: TicketStatus
  pingPongReason?: PingPongReason | null
  reason?: string
  actorUserId: number
  updatePingPongReason: boolean
}

export interface AddAssigneeRequest {
  userId: number
  isPrimary: boolean
}

export interface AddObserverRequest {
  userId: number
  role: ObserverRole
}

export interface CreateCommentRequest {
  authorId: number
  body: string
  isInternal: boolean
  mentionedUserIds?: number[]
}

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
  pingPongOnly: boolean
  slaState: SlaStateOption
  search: string
  groupBy: GroupByOption
  sortBy: SortByOption
  sortDir: SortDirOption
  page: number
  pageSize: number
}
