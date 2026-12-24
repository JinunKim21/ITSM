import { useState } from "react"
import { useQueryClient } from "@tanstack/react-query"
import { toast } from "sonner"
import { useAppDispatch, useAppSelector } from "@/app/hooks"
import { Button } from "@/components/ui/button"
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu"
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog"
import { Textarea } from "@/components/ui/textarea"
import { addAssignee } from "@/features/assignees/api"
import { exportSelectedTickets } from "@/features/export/api"
import { runExport } from "@/features/export/runExport"
import { updateTicketStatus } from "@/features/status-workflow/api"
import { ticketKeys } from "@/shared/api/queryKeys"
import { UserSearchPopover } from "@/features/users/UserSearchPopover"
import { STATUS_META } from "@/shared/lib/enumMeta"
import type { TicketStatus } from "@/shared/api/types"
import { clearSelection, selectBoardQuery } from "./boardSlice"
import { Trans } from "react-i18next"
import { LengthCounter } from "@/shared/components/LengthCounter"
import { INPUT_LIMITS, tooLongMessage } from "@/shared/lib/inputLimits"
import { t } from "@/shared/i18n"

const ALL_STATUSES: TicketStatus[] = ["Received", "Triage", "InProgress", "Resolved", "Reopened", "Closed"]

/** 메뉴에서 고른, 아직 실행하지 않은 일괄 작업. 확인 다이얼로그에서 "실행"을 눌러야 서버에 보낸다. */
type PendingAction = { kind: "status"; status: TicketStatus } | { kind: "assignee"; userId: number; name: string }

/**
 * 게시판 일괄 작업. 메뉴에서 고르면 바로 실행하지 않고 확인 다이얼로그를 먼저 띄운다 —
 * 여러 티켓에 한꺼번에 적용되고(나중엔 티켓마다 알림도 나감) 되돌리기 어려워서.
 * 재오픈은 서버가 사유를 필수로 요구하므로 같은 다이얼로그에서 사유를 받는다.
 */
export function BulkActionBar() {
  const dispatch = useAppDispatch()
  const selectedIds = useAppSelector((s) => s.board.selectedIds)
  const boardQuery = useAppSelector(selectBoardQuery)
  const queryClient = useQueryClient()
  const [pending, setPending] = useState<PendingAction | null>(null)
  const [reason, setReason] = useState("")
  const [running, setRunning] = useState(false)

  if (selectedIds.length === 0) return null

  const ask = (action: PendingAction) => {
    setReason("")
    setPending(action)
  }

  const refreshAndReport = async (label: string, results: PromiseSettledResult<unknown>[]) => {
    await queryClient.invalidateQueries({ queryKey: ticketKeys.all })
    const ok = results.filter((r) => r.status === "fulfilled").length
    const fail = results.length - ok
    if (fail === 0) {
      toast.success(t("board.bulk.doneAll", { label, count: ok }))
    } else {
      toast.warning(t("board.bulk.partial", { label, ok, fail }))
    }
  }

  const needsReason = pending?.kind === "status" && pending.status === "Reopened"

  const run = async () => {
    if (!pending || (needsReason && !reason.trim())) return
    const tooLong = needsReason ? tooLongMessage(t("status.reopenReasonLabel"), reason, INPUT_LIMITS.statusReason) : null
    if (tooLong) {
      toast.error(tooLong)
      return
    }
    setRunning(true)
    try {
      if (pending.kind === "status") {
        const { status } = pending
        const results = await Promise.allSettled(
          selectedIds.map((id) =>
            updateTicketStatus(id, { status, reason: reason.trim() || undefined, updatePingPongReason: false }),
          ),
        )
        await refreshAndReport(t("board.bulk.statusAction", { status: STATUS_META[status].label }), results)
      } else {
        const { userId, name } = pending
        const results = await Promise.allSettled(selectedIds.map((id) => addAssignee(id, { userId, isPrimary: false })))
        await refreshAndReport(t("board.bulk.assigneeAction", { name }), results)
      }
    } finally {
      setRunning(false)
      setPending(null)
    }
  }

  // 선택한 티켓만 Excel로(순서는 지금 정렬 기준)
  const handleExport = () => runExport(() => exportSelectedTickets("xlsx", selectedIds, boardQuery))

  const title =
    pending?.kind === "status"
      ? t("board.bulk.confirmStatus", { status: STATUS_META[pending.status].label })
      : pending?.kind === "assignee"
        ? t("board.bulk.confirmAssignee", { name: pending.name })
        : ""

  return (
    <div className="mb-3 flex flex-wrap items-center gap-3.5 rounded-[10px] border border-primary bg-primary/10 px-4 py-2.5 text-sm">
      <span>
        <Trans
          i18nKey="board.bulk.selected"
          values={{ count: selectedIds.length }}
          components={{ b: <span className="font-mono font-bold text-primary" /> }}
        />
      </span>
      <div className="ml-auto flex flex-wrap gap-2">
        <UserSearchPopover onPick={(u) => ask({ kind: "assignee", userId: u.id, name: u.name })}>
          <Button variant="outline" size="sm">
            {t("board.bulk.assign")}
          </Button>
        </UserSearchPopover>

        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button variant="outline" size="sm">
              {t("board.bulk.changeStatus")}
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent>
            {ALL_STATUSES.map((s) => (
              <DropdownMenuItem key={s} onSelect={() => ask({ kind: "status", status: s })}>
                {STATUS_META[s].label}
              </DropdownMenuItem>
            ))}
          </DropdownMenuContent>
        </DropdownMenu>

        <Button variant="outline" size="sm" onClick={() => void handleExport()}>
          {t("board.bulk.export")}
        </Button>
        <Button variant="ghost" size="sm" onClick={() => dispatch(clearSelection())}>
          {t("board.bulk.clearSelection")}
        </Button>
      </div>

      <Dialog open={pending !== null} onOpenChange={(open) => !open && !running && setPending(null)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>{title}</DialogTitle>
            <DialogDescription>
              <Trans
                i18nKey="board.bulk.appliesTo"
                count={selectedIds.length}
                components={{ b: <b className="text-foreground" /> }}
              />
              {pending?.kind === "status" && t("board.bulk.statusNote")}
              {pending?.kind === "assignee" && t("board.bulk.assigneeNote")}
            </DialogDescription>
          </DialogHeader>
          {needsReason && (
            <div>
              <Textarea
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                placeholder={t("board.bulk.reopenReasonPlaceholder")}
                rows={3}
                autoFocus
              />
              <LengthCounter value={reason} max={INPUT_LIMITS.statusReason} />
            </div>
          )}
          <DialogFooter>
            <Button variant="outline" onClick={() => setPending(null)} disabled={running}>
              {t("common.cancel")}
            </Button>
            <Button onClick={() => void run()} disabled={running || (needsReason && !reason.trim())}>
              {running ? t("common.processing") : t("board.bulk.apply", { count: selectedIds.length })}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}
