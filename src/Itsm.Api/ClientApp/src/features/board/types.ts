import type { AssigneeDto } from "@/features/assignees/types"
import type { PingPongReason, TicketStatus } from "@/shared/api/types"

// 백엔드 Features/Board/BoardDtos.cs, TicketListQuery.cs와 짝.

export interface TicketListItemDto {
  id: number
  ticketNumber: string
  title: string
  systemId: number
  systemName: string
  categoryId: number
  categoryName: string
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
export type GroupByOption = "none" | "status" | "system" | "category" | "assignee"
export type SortByOption = "updatedAt" | "createdAt" | "status" | "ticketNumber"
export type SortDirOption = "asc" | "desc"
export type SlaStateOption = "overdue" | null

export interface TicketListQuery {
  status: TicketStatus[]
  /** 시스템 id 목록(쿼리 systemId=1,2) */
  systemIds: number[]
  /** 카테고리 id 목록(쿼리 categoryId=3) */
  categoryIds: number[]
  assigneeId: number | null
  requesterId: number | null
  observerId: number | null
  pingPongOnly: boolean
  /** false면 종료 티켓은 종료된 지 7일 이내만(서버 기본). true면 종료 티켓 전부("종료"·"내 요청" 탭). */
  includeAllClosed: boolean
  slaState: SlaStateOption
  search: string
  groupBy: GroupByOption
  sortBy: SortByOption
  sortDir: SortDirOption
  /** Group by가 없을 때만 쓴다(페이지 번호 방식). */
  page: number
  pageSize: number
  /** Group by가 있을 때 그룹마다 처음 보여줄 건수. 그룹의 count는 잘리기 전 전체 건수다. */
  groupSize: number
  /** "더 보기"로 펼친 그룹의 건수(그룹 key → 건수). */
  groupLimits: Record<string, number>
}
