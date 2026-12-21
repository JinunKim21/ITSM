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
import { t } from "@/shared/i18n"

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
        aria-label={t("board.columns.selectAll")}
      />
    ),
    cell: ({ row }) => (
      <Checkbox
        checked={row.getIsSelected()}
        onCheckedChange={(v) => row.toggleSelected(!!v)}
        onClick={(e) => e.stopPropagation()}
        aria-label={t("board.columns.selectRow")}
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
    header: () => t("board.columns.title"),
    cell: ({ row }) => {
      const ticket = row.original
      return (
        <div className="max-w-[280px]">
          <div className="flex items-center gap-1.5 text-sm font-semibold text-foreground">
            <span className="truncate">{ticket.title}</span>
            {ticket.assigneeCount === 0 && ticket.status !== "Closed" && (
              <span
                title={t("board.columns.unassignedTitle")}
                className="inline-flex shrink-0 items-center gap-1 rounded bg-priority-normal/10 px-1.5 py-0.5 font-mono text-[10px] text-priority-normal"
              >
                <LinkIcon className="size-2.5" />
                {t("board.columns.unassigned")}
              </span>
            )}
          </div>
          <div className="mt-0.5 text-[11px] text-muted-foreground">{ticket.requesterName}</div>
        </div>
      )
    },
  },
  {
    id: "system",
    header: () => t("board.columns.system"),
    cell: ({ row }) => <ClassificationCell name={row.original.systemName} />,
  },
  {
    id: "category",
    header: () => t("board.columns.category"),
    cell: ({ row }) => <ClassificationCell name={row.original.categoryName} />,
  },
  {
    id: "assignee",
    header: () => t("board.columns.assignee"),
    cell: ({ row }) => (
      <AvatarStack primaryAssignee={row.original.primaryAssignee} assigneeCount={row.original.assigneeCount} />
    ),
  },
  {
    accessorKey: "status",
    header: () => t("board.columns.status"),
    cell: ({ row }) => {
      const ticket = row.original
      return (
        <div>
          <StatusBadge status={ticket.status} />
          {ticket.pingPongReason && <PingPongTag reason={ticket.pingPongReason} />}
        </div>
      )
    },
  },
  {
    id: "sla",
    header: "SLA",
    cell: ({ row }) => {
      const ticket = row.original
      return <SlaTag status={ticket.status} isSlaPaused={ticket.isSlaPaused} isOverdue={ticket.isOverdue} />
    },
  },
  {
    accessorKey: "priority",
    header: () => t("board.columns.priority"),
    cell: ({ row }) => <PriorityDot priority={row.original.priority} />,
  },
  {
    accessorKey: "updatedAt",
    header: () => t("board.columns.updated"),
    cell: ({ row }) => (
      <span className="text-[11.5px] whitespace-nowrap text-muted-foreground">
        {formatRelativeTime(row.original.updatedAt)}
      </span>
    ),
  },
]

/** 시스템·카테고리 이름은 관리자가 정해 길이가 제각각이라 칸 안에서 말줄임, 전체 이름은 툴팁으로. */
function ClassificationCell({ name }: { name: string }) {
  return (
    <div className="truncate text-[12.5px] text-foreground" title={name}>
      {name}
    </div>
  )
}

/** columns 배열과 순서를 맞춘 고정 폭 (colgroup용). 제목 칸만 남는 공간을 채우도록 비워둔다. */
export const BOARD_COLUMN_WIDTHS = [
  "32px", "76px", undefined, "130px", "140px", "110px", "170px", "100px", "90px", "90px",
] as const
