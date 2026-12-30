import type { AddAssigneeRequest, AssigneeDto } from "@/features/assignees/types"
import type { AddObserverRequest, ObserverDto } from "@/features/observers/types"
import type { AddAttachmentRequest, AttachmentDto } from "@/features/attachments/types"
import type { PingPongReason, TicketStatus } from "@/shared/api/types"

// 백엔드 Features/Tickets/TicketDtos.cs, TicketTimelineEntryDto.cs와 짝.

export interface TicketTimelineEntryDto {
  kind: "Comment" | "StatusChange" | "FieldChange"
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
  /** changedBy*는 FieldChange에도 채워진다 */
  changedById?: number
  changedByName?: string
  /** 사람이 입력한 사유. 시스템 이벤트면 한국어 기록 문장 — 화면은 systemReason이 있으면 그걸 번역해 보여 준다. */
  reason?: string
  systemReason?: SystemReason | null
  /** systemReason 문구에 들어가는 값. AutoClosed: 해결 후 경과 일수. */
  systemReasonValue?: number | null

  // kind === "FieldChange" — 값은 바뀐 시점의 이름(번역하지 않음)
  fieldChangeId?: number
  field?: TicketChangeField
  oldValue?: string | null
  newValue?: string | null
}

/** 활동 내역에 남는 필드 변경 — 백엔드 Domain/TicketFieldChange.cs와 같게. */
export type TicketChangeField =
  | "Title"
  | "System"
  | "Category"
  | "AssigneeAdded"
  | "AssigneeRemoved"
  | "PrimaryAssignee"

/** 시스템이 남긴 상태 이벤트의 사유 코드 — 백엔드 Domain/SystemReason.cs와 같게. */
export type SystemReason = "AutoClosed" | "SlaPauseAutoReleased"

export interface TicketDetailDto {
  id: number
  ticketNumber: string
  title: string
  description: string
  requesterId: number
  requesterName: string
  /** 요청자의 소속 회사(법인). 모르면 빈 문자열. */
  requesterCompany: string
  systemId: number
  systemName: string
  categoryId: number
  categoryName: string
  status: TicketStatus
  pingPongReason: PingPongReason | null
  createdAt: string
  updatedAt: string
  resolvedAt: string | null
  closedAt: string | null
  duplicateOfTicketId: number | null
  /**
   * 티켓 버전(서버 RowVersion의 base64). 필드/상태 수정 때 If-Match로 그대로 돌려보낸다 — 해석하지 말 것.
   * 그 사이 다른 사람이 티켓을 바꿨으면 서버가 409 VersionConflict로 거절한다(shared/api/versionConflict.ts).
   */
  version: string
  assignees: AssigneeDto[]
  observers: ObserverDto[]
  /** 첨부 링크(추가한 순). canDelete는 현재 사용자 기준 */
  attachments: AttachmentDto[]
  isSlaPaused: boolean
  isOverdue: boolean
  pausedDurationMinutes: number
  /** 현재 사용자가 이 티켓의 담당자라 내부 메모를 보고 쓸 수 있는지. false면 timeline에서 내부 메모가 이미 빠져 있다. */
  canViewInternalNotes: boolean
  timeline: TicketTimelineEntryDto[]
}

/** 등록한 사람은 보내지 않는다 — 서버가 현재 로그인 사용자로 기록한다. 요청자는 등록한 사람과 다를 수 있다. */
export interface CreateTicketRequest {
  title: string
  description: string
  requesterId: number
  /** 사용 중인 시스템만(features/classification). */
  systemId: number
  /** 사용 중인 카테고리만. SLA 정책이 카테고리별로 정해진다. */
  categoryId: number
  /** 첫 isPrimary=true 항목(없으면 첫 항목)이 대표 담당자 */
  assignees?: AddAssigneeRequest[]
  /** assignees에도 있는 사용자는 서버가 담당자로만 저장 */
  observers?: AddObserverRequest[]
  /** 첨부 링크. 하나라도 올바르지 않으면 티켓을 만들지 않는다 */
  attachments?: AddAttachmentRequest[]
}

/**
 * PATCH /api/tickets/{id} — 상세 모달 "저장" 한 번에 보내는 변경 묶음(서버가 한 트랜잭션으로 저장).
 * 생략한 필드는 그대로. 바뀐 게 없으면 서버는 저장하지 않는다.
 */
export interface UpdateTicketRequest {
  title?: string
  description?: string
  /** 지금 값과 다르면 사용 중인 항목이어야 한다. */
  systemId?: number
  categoryId?: number
  /** 목표 상태. 현재와 같으면 전이 없음. */
  status?: TicketStatus
  /** Reopened로 바꿀 때 필수. */
  statusReason?: string
  /** true일 때만 pingPongReason 반영(null = 지연 사유 해제). */
  updatePingPongReason?: boolean
  pingPongReason?: PingPongReason | null
  /** 저장 후 담당자 전체 목록(빈 배열 = 모두 해제). isPrimary=true인 첫 항목이 대표. */
  assignees?: AddAssigneeRequest[]
  /** 저장 후 참조자 전체 목록. 담당자인 사람은 서버가 참조자에서 뺀다. */
  observers?: AddObserverRequest[]
}
