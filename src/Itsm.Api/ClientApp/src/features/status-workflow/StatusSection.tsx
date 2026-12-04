import { toast } from "sonner"
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select"
import { Button } from "@/components/ui/button"
import { useUpdateTicketStatusMutation } from "./api"
import { ApiError } from "@/shared/api/client"
import { CURRENT_USER_ID } from "@/shared/api/mockUsers"
import { PING_PONG_META, STATUS_META } from "@/shared/lib/enumMeta"
import { ALLOWED_TRANSITIONS } from "./statusTransitions"
import { formatPausedDuration } from "@/shared/lib/format"
import type { PingPongReason, TicketStatus } from "@/shared/api/types"
import type { TicketDetailDto } from "@/features/tickets/types"
import { PauseIcon } from "lucide-react"

const ALL_PING_PONG: PingPongReason[] = ["UserReply", "VendorCheck", "ConditionChange", "Question"]

export function StatusSection({ ticket }: { ticket: TicketDetailDto }) {
  const updateStatus = useUpdateTicketStatusMutation(ticket.id)

  // 현재 상태 + 서버 AllowedTransitions가 허용하는 다음 상태만 셀렉트 옵션으로 노출.
  // 현재 상태를 다시 선택하는 것도 유효한 요청이다(핑퐁 사유만 바뀌는 케이스 — CLAUDE.md 결정 기록 참고).
  const selectableStatuses = [ticket.status, ...ALLOWED_TRANSITIONS[ticket.status]]

  const handleStatusChange = (next: TicketStatus) => {
    if (next === ticket.status) return
    let reason: string | undefined
    if (next === "Reopened") {
      const input = window.prompt("재오픈 사유를 입력해주세요 (필수)")
      if (!input) return
      reason = input
    }
    updateStatus.mutate(
      { status: next, actorUserId: CURRENT_USER_ID, updatePingPongReason: false, reason },
      { onError: (err) => toast.error(err instanceof ApiError ? err.message : "상태 변경에 실패했어요.") },
    )
  }

  const handlePingPongChange = (value: string) => {
    const next: PingPongReason | null = value === "none" ? null : (value as PingPongReason)
    updateStatus.mutate(
      { status: ticket.status, pingPongReason: next, actorUserId: CURRENT_USER_ID, updatePingPongReason: true },
      { onError: (err) => toast.error(err instanceof ApiError ? err.message : "지연 사유 변경에 실패했어요.") },
    )
  }

  const handleClose = () => {
    updateStatus.mutate(
      { status: "Closed", actorUserId: CURRENT_USER_ID, updatePingPongReason: false },
      { onError: (err) => toast.error(err instanceof ApiError ? err.message : "종료에 실패했어요.") },
    )
  }

  const handleReopen = () => {
    const input = window.prompt("재오픈 사유를 입력해주세요 (필수)")
    if (!input) return
    updateStatus.mutate(
      { status: "Reopened", reason: input, actorUserId: CURRENT_USER_ID, updatePingPongReason: false },
      { onError: (err) => toast.error(err instanceof ApiError ? err.message : "재오픈에 실패했어요.") },
    )
  }

  const daysSinceResolved = ticket.resolvedAt
    ? Math.floor((Date.now() - new Date(ticket.resolvedAt).getTime()) / (1000 * 60 * 60 * 24))
    : null

  return (
    <div>
      <div className="mb-2 text-[11px] font-bold tracking-wide text-muted-foreground uppercase">상태</div>
      {/* 상세 모달의 좁은 사이드바(340px)에 맞춰 세로로 쌓는다 */}
      <div className="flex flex-col gap-2">
        <Select value={ticket.status} onValueChange={(v) => handleStatusChange(v as TicketStatus)}>
          <SelectTrigger className="flex-1 font-mono">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {selectableStatuses.map((s) => (
              <SelectItem key={s} value={s}>
                {STATUS_META[s].label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>

        <Select
          value={ticket.pingPongReason ?? "none"}
          onValueChange={handlePingPongChange}
          disabled={ticket.status !== "InProgress"}
        >
          <SelectTrigger className="flex-1 font-mono">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="none">지연 사유 없음 (정상 처리중)</SelectItem>
            {ALL_PING_PONG.map((p) => (
              <SelectItem key={p} value={p}>
                {PING_PONG_META[p]}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>

      {ticket.isSlaPaused && (
        <div className="mt-2.5 rounded-lg border border-status-pingpong/30 bg-status-pingpong/10 px-3.5 py-3 text-xs text-foreground/80">
          <b className="inline-flex items-center gap-1 text-status-pingpong">
            <PauseIcon className="size-3" />
            SLA 타이머 일시정지 중
          </b>{" "}
          — 지연 사유가 해소되면 자동으로 재개돼요. 현재까지{" "}
          <b className="text-status-pingpong">{formatPausedDuration(ticket.pausedDurationMinutes)}</b> 정지 누적.
        </div>
      )}

      {ticket.status === "Resolved" && (
        <div className="mt-2.5 rounded-lg border border-status-resolved/30 bg-status-resolved/10 px-3.5 py-3.5">
          <div className="mb-1.5 text-[12.5px] font-bold text-status-resolved">
            ✓ 해결됨{daysSinceResolved !== null && ` · 해결 후 ${daysSinceResolved}일 경과`}
          </div>
          <p className="mb-3 text-xs leading-relaxed text-muted-foreground">
            요청자 확인이 없으면 영업일 기준 며칠 후 자동으로 종료돼요(정책값은 SlaPolicy 기준). 문제가 재발하면
            요청자가 직접 재오픈할 수 있어요.
          </p>
          <div className="flex gap-2">
            <Button variant="outline" size="sm" className="flex-1" onClick={handleReopen}>
              재오픈
            </Button>
            <Button size="sm" className="flex-1" onClick={handleClose}>
              지금 종료
            </Button>
          </div>
        </div>
      )}
    </div>
  )
}
