import type { AssigneeDto } from "@/features/assignees/types"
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
