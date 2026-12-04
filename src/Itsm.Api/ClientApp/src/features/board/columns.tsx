import type { ColumnDef } from "@tanstack/react-table"
import type { TicketListItemDto } from "./types"
import { Checkbox } from "@/components/ui/checkbox"
import { StatusBadge, PingPongTag } from "@/features/status-workflow/StatusBadge"
import { PriorityDot } from "@/shared/components/PriorityDot"
import { AvatarStack } from "@/features/assignees/AvatarStack"
import { SlaTag } from "@/features/sla/SlaTag"
import { formatRelativeTime } from "@/shared/lib/format"
import { LinkIcon } from "lucide-react"
import type { boardTableFeatures } from "./tableFeatures"

// 정렬/그룹/필터는 서버(GET /api/tickets 쿼리 파라미터)가 이미 처리해서 내려주기 때문에
// (CLAUDE.md "목록 조회 페이징/그룹핑 순서" 참고) 여기 컬럼 정의는 TanStack Table의
// 컬럼 렌더링 + 행 선택(rowSelection) 기능만 담당한다(tableFeatures.ts에 등록된 기능만 사용).
// 컬럼 너비는 columnSizingFeature를 등록하지 않아서 size 옵션 대신 BoardTable.tsx의
// <colgroup>에서 고정폭으로 관리한다(COLUMN_WIDTHS와 이 배열 순서를 맞출 것).
export const boardColumns: ColumnDef<typeof boardTableFeatures, TicketListItemDto>[] = [
  {
    id: "select",
    header: ({ table }) => (
      <Checkbox
        checked={table.getIsAllRowsSelected() || (table.getIsSomeRowsSelected() && "indeterminate")}
        onCheckedChange={(v) => table.toggleAllRowsSelected(!!v)}
        aria-label="전체 선택"
      />
    ),
    cell: ({ row }) => (
      <Checkbox
        checked={row.getIsSelected()}
        onCheckedChange={(v) => row.toggleSelected(!!v)}
        onClick={(e) => e.stopPropagation()}
        aria-label="행 선택"
      />
    ),
  },
  {
    accessorKey: "ticketNumber",
    header: "ID",
    cell: ({ row }) => (
      <span className="font-mono text-[11px] text-muted-foreground whitespace-nowrap">
        {row.original.ticketNumber}
      </span>
    ),
  },
  {
    accessorKey: "title",
    header: "제목",
    cell: ({ row }) => {
      const t = row.original
      return (
        <div className="max-w-[280px]">
          <div className="flex items-center gap-1.5 text-sm font-semibold text-foreground">
            <span className="truncate">{t.title}</span>
            {t.assigneeCount === 0 && t.status !== "Closed" && (
              <span
                title="담당자 미배정"
                className="inline-flex shrink-0 items-center gap-1 rounded bg-priority-normal/10 px-1.5 py-0.5 font-mono text-[10px] text-priority-normal"
              >
                <LinkIcon className="size-2.5" />
                미배정
              </span>
            )}
          </div>
          <div className="mt-0.5 text-[11px] text-muted-foreground">{t.requesterName}</div>
        </div>
      )
    },
  },
  {
    id: "assignee",
    header: "담당자",
    cell: ({ row }) => (
      <AvatarStack primaryAssignee={row.original.primaryAssignee} assigneeCount={row.original.assigneeCount} />
    ),
  },
  {
    accessorKey: "status",
    header: "상태",
    cell: ({ row }) => {
      const t = row.original
      return (
        <div>
          <StatusBadge status={t.status} />
          {t.pingPongReason && <PingPongTag reason={t.pingPongReason} />}
        </div>
      )
    },
  },
  {
    id: "sla",
    header: "SLA",
    cell: ({ row }) => {
      const t = row.original
      return <SlaTag status={t.status} isSlaPaused={t.isSlaPaused} isOverdue={t.isOverdue} />
    },
  },
  {
    accessorKey: "priority",
    header: "우선순위",
    cell: ({ row }) => <PriorityDot priority={row.original.priority} />,
  },
  {
    accessorKey: "updatedAt",
    header: "업데이트",
    cell: ({ row }) => (
      <span className="text-[11.5px] whitespace-nowrap text-muted-foreground">
        {formatRelativeTime(row.original.updatedAt)}
      </span>
    ),
  },
]

/** columns 배열과 순서를 맞춘 고정 폭 (colgroup용). "제목"만 남는 공간을 채우도록 비워둔다. */
export const BOARD_COLUMN_WIDTHS = ["32px", "76px", undefined, "110px", "170px", "100px", "90px", "90px"] as const
