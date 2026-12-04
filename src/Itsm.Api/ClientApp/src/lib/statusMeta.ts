import type { PingPongReason, TicketPriority, TicketStatus, TicketType } from "@/api/types"

// 상태/우선순위/유형/핑퐁 사유의 한글 라벨 + 상태 토큰 클래스 매핑.
// 색은 반드시 docs/design-tokens.md의 status-*/priority-* 토큰만 사용한다(임의 색 추가 금지).

// Tailwind는 소스에 "리터럴로" 등장하는 클래스명만 스캔해서 CSS를 생성하기 때문에
// `bg-status-${key}/10` 같은 동적 문자열 조합은 쓰지 않고, 상태별 클래스 문자열을 통째로 미리 나열해둔다.
export const STATUS_META: Record<
  TicketStatus,
  { label: string; badgeClass: string; textClass: string; dotClass: string }
> = {
  Received: {
    label: "접수됨",
    badgeClass: "bg-status-received/10 text-status-received",
    textClass: "text-status-received",
    dotClass: "bg-status-received",
  },
  Triage: {
    label: "확인중",
    badgeClass: "bg-status-triage/10 text-status-triage",
    textClass: "text-status-triage",
    dotClass: "bg-status-triage",
  },
  InProgress: {
    label: "처리중",
    badgeClass: "bg-status-progress/10 text-status-progress",
    textClass: "text-status-progress",
    dotClass: "bg-status-progress",
  },
  Resolved: {
    label: "해결됨",
    badgeClass: "bg-status-resolved/10 text-status-resolved",
    textClass: "text-status-resolved",
    dotClass: "bg-status-resolved",
  },
  Reopened: {
    label: "재오픈",
    badgeClass: "bg-status-reopened/10 text-status-reopened",
    textClass: "text-status-reopened",
    dotClass: "bg-status-reopened",
  },
  Closed: {
    label: "종료",
    badgeClass: "bg-status-closed/10 text-status-closed",
    textClass: "text-status-closed",
    dotClass: "bg-status-closed",
  },
}

export const PING_PONG_BADGE_CLASS = "bg-status-pingpong/10 text-status-pingpong"

export const PING_PONG_META: Record<PingPongReason, string> = {
  UserReply: "사용자 답변 대기",
  VendorCheck: "협력사/타팀 확인 대기",
  ConditionChange: "조건·상황 변경 확인중",
  Question: "추가 질문 발생",
}

export const TYPE_META: Record<TicketType, string> = {
  Hardware: "하드웨어",
  Account: "계정·권한",
  Software: "소프트웨어",
  Network: "네트워크",
}

export const PRIORITY_META: Record<TicketPriority, { label: string; dotClass: string; textClass: string }> = {
  Urgent: { label: "긴급", dotClass: "bg-priority-urgent", textClass: "text-priority-urgent" },
  Normal: { label: "보통", dotClass: "bg-priority-normal", textClass: "text-priority-normal" },
}

// PATCH /api/tickets/{id}/status 검증 규칙(TicketService.UpdateStatusAsync)과 동일 —
// 버튼 활성/비활성 판단용으로만 프론트에서 미러링. 최종 검증은 항상 서버가 한다.
export const ALLOWED_TRANSITIONS: Record<TicketStatus, TicketStatus[]> = {
  Received: ["Triage", "InProgress"],
  Triage: ["InProgress"],
  InProgress: ["Resolved"],
  Resolved: ["Closed", "Reopened"],
  Reopened: ["InProgress"],
  Closed: [],
}

export const GROUP_BY_LABELS: Record<string, string> = {
  none: "그룹 없음",
  status: "상태",
  priority: "우선순위",
  type: "유형",
  assignee: "담당자",
}

export const SORT_BY_LABELS: Record<string, string> = {
  updatedAt: "최근 업데이트순",
  createdAt: "생성일순",
  priority: "우선순위순",
  status: "상태순",
  ticketNumber: "티켓번호순",
}
