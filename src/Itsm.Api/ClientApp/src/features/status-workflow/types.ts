import type { PingPongReason, TicketStatus } from "@/shared/api/types"

// 백엔드 Features/StatusWorkflow/StatusDtos.cs와 짝.

export interface UpdateTicketStatusRequest {
  status: TicketStatus
  pingPongReason?: PingPongReason | null
  reason?: string
  actorUserId: number
  updatePingPongReason: boolean
}
