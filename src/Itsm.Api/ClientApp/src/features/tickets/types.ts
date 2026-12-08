import type { AddAssigneeRequest, AssigneeDto } from "@/features/assignees/types"
import type { AddObserverRequest, ObserverDto } from "@/features/observers/types"
import type { PingPongReason, TicketPriority, TicketStatus, TicketType } from "@/shared/api/types"

// 백엔드 Features/Tickets/TicketDtos.cs, TicketTimelineEntryDto.cs와 짝.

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

/** 등록한 사람은 보내지 않는다 — 서버가 현재 로그인 사용자로 기록한다. 요청자는 등록한 사람과 다를 수 있다. */
export interface CreateTicketRequest {
  title: string
  description: string
  requesterId: number
  type: TicketType
  priority: TicketPriority
  /** 첫 isPrimary=true 항목(없으면 첫 항목)이 대표 담당자 */
  assignees?: AddAssigneeRequest[]
  /** assignees에도 있는 사용자는 서버가 담당자로만 저장 */
  observers?: AddObserverRequest[]
}

export interface UpdateTicketRequest {
  title?: string
  description?: string
  type?: TicketType
  priority?: TicketPriority
  duplicateOfTicketId?: number
}
