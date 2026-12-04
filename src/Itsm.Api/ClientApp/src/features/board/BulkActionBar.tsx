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
import { CURRENT_USER_ID, MOCK_USERS } from "@/shared/api/mockUsers"
import { STATUS_META } from "@/shared/lib/enumMeta"
import type { TicketStatus } from "@/shared/api/types"
import { clearSelection } from "./boardSlice"

const ALL_STATUSES: TicketStatus[] = ["Received", "Triage", "InProgress", "Resolved", "Reopened", "Closed"]

export function BulkActionBar() {
  const dispatch = useAppDispatch()
  const selectedIds = useAppSelector((s) => s.board.selectedIds)
  const queryClient = useQueryClient()
  // Reopened는 서버가 Reason을 필수로 요구한다(재오픈 전이 규칙) — 벌크로 걸 때도 사유를 먼저 받는다.
  const [reopenDialogOpen, setReopenDialogOpen] = useState(false)
  const [reopenReason, setReopenReason] = useState("")

  if (selectedIds.length === 0) return null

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

  const handleBulkStatus = async (status: TicketStatus, reason?: string) => {
    const results = await Promise.allSettled(
      selectedIds.map((id) =>
        updateTicketStatus(id, { status, reason, actorUserId: CURRENT_USER_ID, updatePingPongReason: false }),
      ),
    )
    await refreshAndReport(`상태를 "${STATUS_META[status].label}"(으)로 일괄 변경`, results)
  }

  const handleStatusMenuSelect = (status: TicketStatus) => {
    if (status === "Reopened") {
      setReopenReason("")
      setReopenDialogOpen(true)
      return
    }
    void handleBulkStatus(status)
  }

  const handleConfirmReopen = () => {
    const reason = reopenReason.trim()
    if (!reason) return
    setReopenDialogOpen(false)
    void handleBulkStatus("Reopened", reason)
  }

  const handleBulkAssignee = async (userId: number) => {
    const results = await Promise.allSettled(
      selectedIds.map((id) => addAssignee(id, { userId, isPrimary: false })),
    )
    const name = MOCK_USERS.find((u) => u.id === userId)?.name ?? String(userId)
    await refreshAndReport(`"${name}" 담당자 일괄 지정`, results)
  }

  const handleExport = async () => {
    try {
      await exportTickets("xlsx")
      toast.success("내보내기를 시작했어요.")
    } catch (err) {
      toast.info(err instanceof ApiError ? err.message : "내보내기에 실패했어요.")
    }
  }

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
              <DropdownMenuItem key={u.id} onSelect={() => void handleBulkAssignee(u.id)}>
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
              <DropdownMenuItem key={s} onSelect={() => handleStatusMenuSelect(s)}>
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

      <Dialog open={reopenDialogOpen} onOpenChange={setReopenDialogOpen}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>재오픈 사유 입력</DialogTitle>
            <DialogDescription>
              선택한 {selectedIds.length}건을 &quot;재오픈&quot; 상태로 바꿉니다. 사유는 필수예요.
            </DialogDescription>
          </DialogHeader>
          <Textarea
            value={reopenReason}
            onChange={(e) => setReopenReason(e.target.value)}
            placeholder="예: 동일 증상 재발 확인됨"
            rows={3}
            autoFocus
          />
          <DialogFooter>
            <Button variant="outline" onClick={() => setReopenDialogOpen(false)}>
              취소
            </Button>
            <Button onClick={handleConfirmReopen} disabled={!reopenReason.trim()}>
              재오픈 확정
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}
