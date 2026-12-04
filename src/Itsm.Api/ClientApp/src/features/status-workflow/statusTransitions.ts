import type { TicketStatus } from "@/shared/api/types"

// 백엔드 Features/StatusWorkflow/StatusTransitions.cs와 동일한 규칙 —
// 버튼 활성/비활성 판단용으로만 프론트에서 미러링. 최종 검증은 항상 서버가 한다.
export const ALLOWED_TRANSITIONS: Record<TicketStatus, TicketStatus[]> = {
  Received: ["Triage", "InProgress"],
  Triage: ["InProgress"],
  InProgress: ["Resolved"],
  Resolved: ["Closed", "Reopened"],
  Reopened: ["InProgress"],
  Closed: [],
}
