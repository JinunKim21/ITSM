import type { TicketGroupDto, TicketListItemDto, TicketListQuery, TicketListResponse } from "./types"
import { STATUS_META, PRIORITY_META } from "@/shared/lib/enumMeta"
import { GROUP_BY_LABELS } from "./labels"

// 개발 초기(API 미연동) 단계에서 게시판 UI(필터/그룹/정렬/벌크액션)를 먼저 확인하기 위한 목 데이터.
// docs/itsm_renewal_mockup.html의 TICKETS 배열을 TicketListItemDto 계약 형태로 옮긴 것.
// VITE_USE_MOCK_TICKETS=true일 때만 features/board/BoardPage.tsx에서 이걸 쓰고,
// 기본값은 항상 실제 GET /api/tickets를 호출한다 (App.tsx 참고).

function asAssignee(name: string, department: string, isPrimary = true) {
  return {
    userId: Math.abs(hashCode(name)),
    name,
    department,
    isPrimary,
    assignedAt: "2026-08-09T16:20:00Z",
  }
}

function hashCode(s: string): number {
  let h = 0
  for (const ch of s) h = (h << 5) - h + ch.charCodeAt(0)
  return h
}

export const MOCK_TICKET_ITEMS: TicketListItemDto[] = [
  {
    id: 1042,
    ticketNumber: "HD-1042",
    title: "노트북 배터리가 30분 만에 방전돼요",
    systemId: 9,
    systemName: "기타",
    categoryId: 2,
    categoryName: "Bug/Error",
    priority: "Normal",
    status: "InProgress",
    pingPongReason: null,
    requesterId: 101,
    requesterName: "김도윤",
    primaryAssignee: asAssignee("이현우", "IT지원팀"),
    assigneeCount: 2,
    createdAt: "2026-08-09T14:03:00Z",
    updatedAt: "2026-08-30T23:48:00Z",
    resolvedAt: null,
    isSlaPaused: false,
    isOverdue: false,
  },
  {
    id: 1041,
    ticketNumber: "HD-1041",
    title: "회사 메일에 로그인이 안돼요",
    systemId: 9,
    systemName: "기타",
    categoryId: 6,
    categoryName: "System Admin Req",
    priority: "Urgent",
    status: "InProgress",
    pingPongReason: "VendorCheck",
    requesterId: 102,
    requesterName: "박서연",
    primaryAssignee: asAssignee("정민", "IT지원팀"),
    assigneeCount: 1,
    createdAt: "2026-08-11T09:12:00Z",
    updatedAt: "2026-08-31T13:20:00Z",
    resolvedAt: null,
    isSlaPaused: true,
    isOverdue: false,
  },
  {
    id: 1039,
    ticketNumber: "HD-1039",
    title: "Figma 라이선스 추가 요청",
    systemId: 8,
    systemName: "SAP",
    categoryId: 2,
    categoryName: "Bug/Error",
    priority: "Normal",
    status: "InProgress",
    pingPongReason: "UserReply",
    requesterId: 103,
    requesterName: "최유진",
    primaryAssignee: asAssignee("이현우", "IT지원팀"),
    assigneeCount: 1,
    createdAt: "2026-08-10T11:00:00Z",
    updatedAt: "2026-08-31T12:40:00Z",
    resolvedAt: null,
    isSlaPaused: true,
    isOverdue: false,
  },
  {
    id: 1035,
    ticketNumber: "HD-1035",
    title: "VPN 연결 계속 끊김",
    systemId: 9,
    systemName: "기타",
    categoryId: 2,
    categoryName: "Bug/Error",
    priority: "Normal",
    status: "Triage",
    pingPongReason: null,
    requesterId: 104,
    requesterName: "한지민",
    primaryAssignee: null,
    assigneeCount: 0,
    createdAt: "2026-08-10T08:55:00Z",
    updatedAt: "2026-08-31T11:30:00Z",
    resolvedAt: null,
    isSlaPaused: false,
    isOverdue: true,
  },
  {
    id: 1030,
    ticketNumber: "HD-1030",
    title: "모니터 지급 요청 (신규 입사자)",
    systemId: 9,
    systemName: "기타",
    categoryId: 2,
    categoryName: "Bug/Error",
    priority: "Normal",
    status: "Resolved",
    pingPongReason: null,
    requesterId: 105,
    requesterName: "오세훈",
    primaryAssignee: asAssignee("정민", "IT지원팀"),
    assigneeCount: 1,
    createdAt: "2026-08-08T09:00:00Z",
    updatedAt: "2026-08-30T13:00:00Z",
    resolvedAt: "2026-08-30T13:00:00Z",
    isSlaPaused: false,
    isOverdue: false,
  },
  {
    id: 1021,
    ticketNumber: "HD-1021",
    title: "사내 그룹웨어 접속 오류",
    systemId: 8,
    systemName: "SAP",
    categoryId: 2,
    categoryName: "Bug/Error",
    priority: "Urgent",
    status: "Reopened",
    pingPongReason: null,
    requesterId: 106,
    requesterName: "윤서아",
    primaryAssignee: asAssignee("이현우", "IT지원팀"),
    assigneeCount: 1,
    createdAt: "2026-08-07T00:00:00Z",
    updatedAt: "2026-08-31T08:40:00Z",
    resolvedAt: null,
    isSlaPaused: false,
    isOverdue: true,
  },
  {
    id: 1018,
    ticketNumber: "HD-1018",
    title: "회의실 A 프로젝터 화면 안나옴",
    systemId: 9,
    systemName: "기타",
    categoryId: 2,
    categoryName: "Bug/Error",
    priority: "Normal",
    status: "Closed",
    pingPongReason: null,
    requesterId: 107,
    requesterName: "조하늘",
    primaryAssignee: asAssignee("정민", "IT지원팀"),
    assigneeCount: 1,
    createdAt: "2026-08-05T00:00:00Z",
    updatedAt: "2026-08-29T17:00:00Z",
    resolvedAt: "2026-08-29T17:00:00Z",
    isSlaPaused: false,
    isOverdue: false,
  },
  {
    id: 1044,
    ticketNumber: "HD-1044",
    title: "신규 입사자 계정 생성 요청",
    systemId: 9,
    systemName: "기타",
    categoryId: 6,
    categoryName: "System Admin Req",
    priority: "Normal",
    status: "Received",
    pingPongReason: null,
    requesterId: 108,
    requesterName: "장하은",
    primaryAssignee: null,
    assigneeCount: 0,
    createdAt: "2026-08-31T09:10:00Z",
    updatedAt: "2026-08-31T09:10:00Z",
    resolvedAt: null,
    isSlaPaused: false,
    isOverdue: false,
  },
]

function groupKeyFor(item: TicketListItemDto, groupBy: TicketListQuery["groupBy"]): { key: string; label: string } {
  switch (groupBy) {
    case "status":
      return { key: item.status, label: STATUS_META[item.status].label }
    case "priority":
      return { key: item.priority, label: PRIORITY_META[item.priority].label }
    case "system":
      return { key: String(item.systemId), label: item.systemName }
    case "category":
      return { key: String(item.categoryId), label: item.categoryName }
    case "assignee":
      return item.primaryAssignee
        ? { key: String(item.primaryAssignee.userId), label: item.primaryAssignee.name }
        : { key: "unassigned", label: "미배정" }
    default:
      return { key: "all", label: "전체" }
  }
}

/** 백엔드 BoardService.GetTicketListAsync와 같은 방식(필터→정렬→ 그룹 없으면 페이징 / 그룹 있으면 그룹별 앞 N건)으로 목 데이터를 가공. */
export function buildMockTicketListResponse(query: TicketListQuery): TicketListResponse {
  let items = MOCK_TICKET_ITEMS.filter((t) => {
    if (query.status.length > 0 && !query.status.includes(t.status)) return false
    if (query.priority.length > 0 && !query.priority.includes(t.priority)) return false
    if (query.systemIds.length > 0 && !query.systemIds.includes(t.systemId)) return false
    if (query.categoryIds.length > 0 && !query.categoryIds.includes(t.categoryId)) return false
    if (query.assigneeId !== null && t.primaryAssignee?.userId !== query.assigneeId) return false
    if (query.observerId !== null) return false // mock 목록 데이터에는 참조자 정보가 없다("내 참조"는 실제 API로 확인)
    if (query.pingPongOnly && !t.pingPongReason) return false
    if (query.slaState === "overdue" && !t.isOverdue) return false
    if (query.search) {
      const q = query.search.toLowerCase()
      const hit =
        t.title.toLowerCase().includes(q) ||
        t.ticketNumber.toLowerCase().includes(q) ||
        t.requesterName.toLowerCase().includes(q)
      if (!hit) return false
    }
    return true
  })

  const dir = query.sortDir === "asc" ? 1 : -1
  items = [...items].sort((a, b) => {
    switch (query.sortBy) {
      case "createdAt":
        return dir * (new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime())
      case "priority":
        return dir * ((a.priority === "Urgent" ? 0 : 1) - (b.priority === "Urgent" ? 0 : 1))
      case "status":
        return dir * a.status.localeCompare(b.status)
      case "ticketNumber":
        return dir * a.ticketNumber.localeCompare(b.ticketNumber)
      case "updatedAt":
      default:
        return dir * (new Date(a.updatedAt).getTime() - new Date(b.updatedAt).getTime())
    }
  })

  const totalCount = items.length

  if (query.groupBy === "none") {
    const start = (query.page - 1) * query.pageSize
    const pageItems = items.slice(start, start + query.pageSize)
    return {
      groups: [{ key: "all", label: GROUP_BY_LABELS.none, count: pageItems.length, items: pageItems }],
      totalCount,
    }
  }

  // 그룹 순서는 서버와 달리 처음 나온 순서(목 데이터 확인용이라 단순하게). count는 자르기 전 전체 건수.
  const groupMap = new Map<string, TicketGroupDto>()
  for (const item of items) {
    const { key, label } = groupKeyFor(item, query.groupBy)
    let group = groupMap.get(key)
    if (!group) {
      group = { key, label, count: 0, items: [] }
      groupMap.set(key, group)
    }
    group.items.push(item)
    group.count += 1
  }
  for (const group of groupMap.values()) {
    group.items = group.items.slice(0, query.groupLimits[group.key] ?? query.groupSize)
  }

  return { groups: Array.from(groupMap.values()), totalCount }
}
