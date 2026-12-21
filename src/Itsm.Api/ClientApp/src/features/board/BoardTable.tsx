import { Fragment, useMemo, useState } from "react"
import { flexRender, useTable, type RowSelectionState } from "@tanstack/react-table"
import type { TicketGroupDto, TicketListItemDto } from "./types"
import { BOARD_COLUMN_WIDTHS, boardColumns } from "./columns"
import { boardTableFeatures } from "./tableFeatures"
import { ChevronDownIcon } from "lucide-react"
import { cn } from "@/lib/utils"
import { t } from "@/shared/i18n"
import { groupLabel } from "./labels"
import { GROUP_SIZE_STEP } from "./boardSlice"

interface BoardTableProps {
  groups: TicketGroupDto[]
  selectedIds: number[]
  onSelectedIdsChange: (ids: number[]) => void
  onRowClick: (id: number) => void
  /** 그룹의 "더 보기" — 그룹 count(전체)가 내려온 items보다 많을 때만 버튼이 보인다. */
  onShowMore?: (groupKey: string) => void
  isFetching?: boolean
}

/**
 * TanStack Table(v9) 기반 게시판 테이블.
 *
 * 정렬/필터/그룹 자체는 서버(GET /api/tickets)가 이미 끝내서 `groups`로 내려주기 때문에
 * (mock 모드에서는 features/board/mockTickets.ts가 동일한 순서로 흉내낸다), 여기서는
 * TanStack Table의 컬럼 정의·셀 렌더링·행 선택(rowSelection) 기능만 사용한다
 * (tableFeatures.ts에서 rowSelectionFeature만 등록 — 나머지 기능은 안 씀).
 * 그룹 헤더 행은 TanStack의 grouping 기능 대신, 서버가 이미 나눠준 group 경계를 그대로 그린다.
 * Group by가 있으면 서버는 그룹마다 앞 N건 + 전체 건수(count)를 주므로, 남은 게 있는 그룹 아래에
 * "더 보기" 행을 둔다(CLAUDE.md "목록 조회 페이징/그룹핑" 결정 기록 참고).
 */
export function BoardTable({
  groups,
  selectedIds,
  onSelectedIdsChange,
  onRowClick,
  onShowMore,
  isFetching,
}: BoardTableProps) {
  const [collapsedGroups, setCollapsedGroups] = useState<Set<string>>(new Set())

  const flatItems = useMemo(() => groups.flatMap((g) => g.items), [groups])

  const rowSelection: RowSelectionState = useMemo(() => {
    const map: RowSelectionState = {}
    for (const id of selectedIds) map[String(id)] = true
    return map
  }, [selectedIds])

  const table = useTable<typeof boardTableFeatures, TicketListItemDto>({
    features: boardTableFeatures,
    data: flatItems,
    columns: boardColumns,
    getRowId: (row) => String(row.id),
    state: { rowSelection },
    onRowSelectionChange: (updater) => {
      const next = typeof updater === "function" ? updater(rowSelection) : updater
      onSelectedIdsChange(
        Object.keys(next)
          .filter((key) => next[key])
          .map(Number),
      )
    },
    enableRowSelection: true,
  })

  const toggleGroup = (key: string) => {
    setCollapsedGroups((prev) => {
      const next = new Set(prev)
      if (next.has(key)) next.delete(key)
      else next.add(key)
      return next
    })
  }

  const showGroupHeaders = groups.length > 1 || (groups.length === 1 && groups[0].key !== "all")

  return (
    <div className={cn("overflow-x-auto rounded-[10px] border border-border bg-card", isFetching && "opacity-70")}>
      {/* table-fixed: colgroup 폭을 그대로 지키고 제목 칸이 나머지를 다 쓴다. 최소 폭보다 좁은 창에서는 제목을 짓누르지 않고 가로 스크롤. */}
      <table className="w-full min-w-[1100px] table-fixed border-collapse">
        <colgroup>
          {BOARD_COLUMN_WIDTHS.map((w, i) => (
            <col key={i} style={w ? { width: w } : undefined} />
          ))}
        </colgroup>
        <thead>
          {table.getHeaderGroups().map((headerGroup) => (
            <tr key={headerGroup.id} className="bg-secondary">
              {headerGroup.headers.map((header) => (
                <th
                  key={header.id}
                  className="border-b border-border px-3 py-2.5 text-left font-mono text-[10.5px] font-bold tracking-wide text-muted-foreground uppercase"
                >
                  {header.isPlaceholder ? null : flexRender(header.column.columnDef.header, header.getContext())}
                </th>
              ))}
            </tr>
          ))}
        </thead>
        <tbody>
          {flatItems.length === 0 && (
            <tr>
              <td colSpan={boardColumns.length} className="px-4 py-14 text-center text-sm text-muted-foreground">
                {t("board.empty")}
              </td>
            </tr>
          )}
          {(() => {
            const rowById = new Map(table.getRowModel().rows.map((row) => [row.original.id, row]))
            const renderRow = (id: number) => {
              const row = rowById.get(id)
              if (!row) return null
              return (
                <tr
                  key={row.id}
                  className="cursor-pointer border-b border-border last:border-b-0 hover:bg-secondary/50"
                  onClick={() => onRowClick(row.original.id)}
                >
                  {row.getAllCells().map((cell) => (
                    <td key={cell.id} className="px-3 py-3 align-middle">
                      {flexRender(cell.column.columnDef.cell, cell.getContext())}
                    </td>
                  ))}
                </tr>
              )
            }

            if (!showGroupHeaders) return flatItems.map((item) => renderRow(item.id))

            return groups.map((group) => {
              if (group.items.length === 0) return null
              const collapsed = collapsedGroups.has(group.key)
              const remaining = group.count - group.items.length
              return (
                <Fragment key={group.key}>
                  <tr
                    className="cursor-pointer bg-secondary/60 hover:bg-secondary"
                    onClick={() => toggleGroup(group.key)}
                  >
                    <td colSpan={boardColumns.length} className="border-b border-border px-3.5 py-2">
                      <span className="inline-flex items-center gap-1.5 text-xs font-bold text-foreground">
                        <ChevronDownIcon
                          className={cn(
                            "size-3.5 text-muted-foreground transition-transform",
                            collapsed && "-rotate-90",
                          )}
                        />
                        {groupLabel(group.key, group.label)}
                        <span className="font-mono text-[10.5px] font-medium text-muted-foreground">
                          {t("board.groupCount", { count: group.count })}
                        </span>
                      </span>
                    </td>
                  </tr>
                  {!collapsed && group.items.map((item) => renderRow(item.id))}
                  {!collapsed && remaining > 0 && onShowMore && (
                    <tr className="border-b border-border">
                      <td colSpan={boardColumns.length} className="px-3 py-1.5 text-center">
                        <button
                          type="button"
                          className="rounded-md px-3 py-1 text-xs font-medium text-muted-foreground hover:bg-secondary hover:text-foreground"
                          onClick={() => onShowMore(group.key)}
                        >
                          {t("board.showMore", { count: Math.min(remaining, GROUP_SIZE_STEP), remaining })}
                        </button>
                      </td>
                    </tr>
                  )}
                </Fragment>
              )
            })
          })()}
        </tbody>
      </table>
    </div>
  )
}
