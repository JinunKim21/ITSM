import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select"
import { Button } from "@/components/ui/button"
import { Textarea } from "@/components/ui/textarea"
import { ChangedMark } from "@/features/tickets/detailLayout"
import type { TicketEdits } from "@/features/tickets/useTicketEdits"
import { PING_PONG_META, STATUS_META } from "@/shared/lib/enumMeta"
import { ALLOWED_TRANSITIONS } from "./statusTransitions"
import { formatPausedDuration } from "@/shared/lib/format"
import type { PingPongReason, TicketStatus } from "@/shared/api/types"
import type { TicketDetailDto } from "@/features/tickets/types"
import { PauseIcon } from "lucide-react"
import { LengthCounter } from "@/shared/components/LengthCounter"
import { INPUT_LIMITS } from "@/shared/lib/inputLimits"
import { t } from "@/shared/i18n"
import { Trans } from "react-i18next"

const ALL_PING_PONG: PingPongReason[] = ["UserReply", "VendorCheck", "ConditionChange", "Question"]

/**
 * 상세 모달의 상태·지연 사유 섹션. 고르는 즉시 서버에 보내지 않고 "저장 전 변경"(useTicketEdits)에 담는다 —
 * 상세 모달 하단의 "저장"이 담당자·참조자 변경과 함께 PATCH /api/tickets/{id} 한 번으로 보낸다.
 * 전이 규칙은 서버(StatusChange)와 같은 ALLOWED_TRANSITIONS를 따르고, 한 번 저장에 한 단계만 전이한다.
 */
export function StatusSection({ ticket, edits }: { ticket: TicketDetailDto; edits: TicketEdits }) {
  // 저장된 상태 + 거기서 갈 수 있는 다음 상태만 노출(저장 전에 되돌리려면 원래 상태를 다시 고르면 된다).
  const selectableStatuses = [ticket.status, ...ALLOWED_TRANSITIONS[ticket.status]]

  const daysSinceResolved = ticket.resolvedAt
    ? Math.floor((Date.now() - new Date(ticket.resolvedAt).getTime()) / (1000 * 60 * 60 * 24))
    : null

  return (
    <div>
      <div className="mb-2 text-[11px] font-bold tracking-wide text-muted-foreground uppercase">
        {t("status.label")}
        <ChangedMark show={edits.changed.status || edits.changed.pingPong} />
      </div>
      {/* 상세 모달의 좁은 사이드바(340px)에 맞춰 세로로 쌓는다 */}
      <div className="flex flex-col gap-2">
        <Select value={edits.status} onValueChange={(v) => edits.setStatus(v as TicketStatus)} disabled={ticket.status === "Closed"}>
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

        {edits.changed.status && edits.status === "Reopened" && (
          <div>
            <Textarea
              value={edits.statusReason}
              onChange={(e) => edits.setStatusReason(e.target.value)}
              placeholder={t("status.reopenReasonPlaceholder")}
              rows={2}
              className="text-xs"
            />
            <LengthCounter value={edits.statusReason} max={INPUT_LIMITS.statusReason} />
          </div>
        )}

        <Select
          value={edits.pingPongReason ?? "none"}
          onValueChange={(v) => edits.setPingPongReason(v === "none" ? null : (v as PingPongReason))}
          disabled={edits.status !== "InProgress"}
        >
          <SelectTrigger className="flex-1 font-mono">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="none">{t("status.noPingPong")}</SelectItem>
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
            {t("status.slaPausedTitle")}
          </b>
          <Trans
            i18nKey="status.slaPausedText"
            values={{ duration: formatPausedDuration(ticket.pausedDurationMinutes) }}
            components={{ b: <b className="text-status-pingpong" /> }}
          />
        </div>
      )}

      {ticket.status === "Resolved" && (
        <div className="mt-2.5 rounded-lg border border-status-resolved/30 bg-status-resolved/10 px-3.5 py-3.5">
          <div className="mb-1.5 text-[12.5px] font-bold text-status-resolved">
            {t("status.resolvedTitle")}
            {daysSinceResolved !== null && t("status.resolvedDays", { count: daysSinceResolved })}
          </div>
          <p className="mb-3 text-xs leading-relaxed text-muted-foreground">
            <Trans i18nKey="status.resolvedHelp" components={{ b: <b className="text-foreground" /> }} />
          </p>
          <div className="flex gap-2">
            <Button
              variant={edits.status === "Reopened" ? "default" : "outline"}
              size="sm"
              className="flex-1"
              onClick={() => edits.setStatus("Reopened")}
            >
              {t("status.reopen")}
            </Button>
            <Button
              variant={edits.status === "Closed" ? "default" : "outline"}
              size="sm"
              className="flex-1"
              onClick={() => edits.setStatus("Closed")}
            >
              {t("status.closeNow")}
            </Button>
          </div>
        </div>
      )}
    </div>
  )
}
