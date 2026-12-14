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
import { exportTickets } from "@/features/export/api"
import { updateTicketStatus } from "@/features/status-workflow/api"
import { ticketKeys } from "@/shared/api/queryKeys"
import { ApiError } from "@/shared/api/client"
import { MOCK_USERS } from "@/shared/api/mockUsers"
import { STATUS_META } from "@/shared/lib/enumMeta"
import type { TicketStatus } from "@/shared/api/types"
import { clearSelection } from "./boardSlice"

const ALL_STATUSES: TicketStatus[] = ["Received", "Triage", "InProgress", "Resolved", "Reopened", "Closed"]

/** 메뉴에서 고른, 아직 실행하지 않은 일괄 작업. 확인 다이얼로그에서 "실행"을 눌러야 서버에 보낸다. */
type PendingAction = { kind: "status"; status: TicketStatus } | { kind: "assignee"; userId: number }

const userName = (userId: number) => MOCK_USERS.find((u) => u.id === userId)?.name ?? String(userId)

/**
 * 게시판 일괄 작업. 메뉴에서 고르면 바로 실행하지 않고 확인 다이얼로그를 먼저 띄운다 —
 * 여러 티켓에 한꺼번에 적용되고(나중엔 티켓마다 알림도 나감) 되돌리기 어려워서.
 * 재오픈은 서버가 사유를 필수로 요구하므로 같은 다이얼로그에서 사유를 받는다.
 */
export function BulkActionBar() {
  const dispatch = useAppDispatch()
  const selectedIds = useAppSelector((s) => s.board.selectedIds)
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
      toast.success(`${label} — ${ok}건 처리했어요.`)
    } else {
      toast.warning(`${label} — ${ok}건 성공, ${fail}건 실패(상태 전이 규칙 등으로 거부됐을 수 있어요).`)
    }
  }

  const needsReason = pending?.kind === "status" && pending.status === "Reopened"

  const run = async () => {
    if (!pending || (needsReason && !reason.trim())) return
    setRunning(true)
    try {
      if (pending.kind === "status") {
        const { status } = pending
        const results = await Promise.allSettled(
          selectedIds.map((id) =>
            updateTicketStatus(id, { status, reason: reason.trim() || undefined, updatePingPongReason: false }),
          ),
        )
        await refreshAndReport(`상태를 "${STATUS_META[status].label}"(으)로 일괄 변경`, results)
      } else {
        const { userId } = pending
        const results = await Promise.allSettled(selectedIds.map((id) => addAssignee(id, { userId, isPrimary: false })))
        await refreshAndReport(`"${userName(userId)}" 담당자 일괄 지정`, results)
      }
    } finally {
      setRunning(false)
      setPending(null)
    }
  }

  const handleExport = async () => {
    try {
      await exportTickets("xlsx")
      toast.success("내보내기를 시작했어요.")
    } catch (err) {
      toast.info(err instanceof ApiError ? err.message : "내보내기에 실패했어요.")
    }
  }

  const title =
    pending?.kind === "status"
      ? `상태를 "${STATUS_META[pending.status].label}"(으)로 바꿀까요?`
      : pending?.kind === "assignee"
        ? `"${userName(pending.userId)}"님을 담당자로 지정할까요?`
        : ""

  return (
    <div className="mb-3 flex flex-wrap items-center gap-3.5 rounded-[10px] border border-primary bg-primary/10 px-4 py-2.5 text-sm">
      <span>
        <span className="font-mono font-bold text-primary">{selectedIds.length}</span>건 선택됨
      </span>
      <div className="ml-auto flex flex-wrap gap-2">
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button variant="outline" size="sm">
              담당자 일괄 지정
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent>
            {MOCK_USERS.map((u) => (
              <DropdownMenuItem key={u.id} onSelect={() => ask({ kind: "assignee", userId: u.id })}>
                {u.name} · {u.department}
              </DropdownMenuItem>
            ))}
          </DropdownMenuContent>
        </DropdownMenu>

        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button variant="outline" size="sm">
              상태 일괄 변경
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
          내보내기
        </Button>
        <Button variant="ghost" size="sm" onClick={() => dispatch(clearSelection())}>
          선택 해제
        </Button>
      </div>

      <Dialog open={pending !== null} onOpenChange={(open) => !open && !running && setPending(null)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>{title}</DialogTitle>
            <DialogDescription>
              선택한 <b className="text-foreground">{selectedIds.length}건</b>에 한꺼번에 적용돼요.
              {pending?.kind === "status" && " 전이 규칙에 맞지 않는 티켓은 건너뛰어요."}
              {pending?.kind === "assignee" && " 이미 담당자인 티켓은 그대로예요(대표 담당자는 바뀌지 않음)."}
            </DialogDescription>
          </DialogHeader>
          {needsReason && (
            <Textarea
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder="재오픈 사유 (필수) — 예: 동일 증상 재발 확인됨"
              rows={3}
              autoFocus
            />
          )}
          <DialogFooter>
            <Button variant="outline" onClick={() => setPending(null)} disabled={running}>
              취소
            </Button>
            <Button onClick={() => void run()} disabled={running || (needsReason && !reason.trim())}>
              {running ? "처리 중..." : `${selectedIds.length}건 적용`}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}
