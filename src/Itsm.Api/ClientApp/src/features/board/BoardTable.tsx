import { Fragment, useMemo, useState } from "react"
import { flexRender, useTable, type RowSelectionState } from "@tanstack/react-table"
import type { TicketGroupDto, TicketListItemDto } from "./types"
import { BOARD_COLUMN_WIDTHS, boardColumns } from "./columns"
import { boardTableFeatures } from "./tableFeatures"
import { ChevronDownIcon } from "lucide-react"
import { cn } from "@/lib/utils"
import { t } from "@/shared/i18n"
import { groupLabel } from "./labels"

interface BoardTableProps {
  groups: TicketGroupDto[]
  selectedIds: number[]
  onSelectedIdsChange: (ids: number[]) => void
  onRowClick: (id: number) => void
  isFetching?: boolean
}

/**
 * TanStack Table(v9) 기반 게시판 테이블.
 *
 * 정렬/필터/그룹 자체는 서버(GET /api/tickets)가 이미 끝내서 `groups`로 내려주기 때문에
 * (mock 모드에서는 features/board/mockTickets.ts가 동일한 순서로 흉내낸다), 여기서는
 * TanStack Table의 컬럼 정의·셀 렌더링·행 선택(rowSelection) 기능만 사용한다
 * (tableFeatures.ts에서 rowSelectionFeature만 등록 — 나머지 기능은 안 씀).
 * 그룹 헤더 행은 TanStack의 grouping 기능 대신, 서버가 이미 나눠준 group 경계를 그대로 그린다 —
 * "서버가 페이지 단위로 그룹핑까지 마쳐서 내려준다"는 설계와 맞추기 위함(CLAUDE.md 결정 기록 참고).
 */
export function BoardTable({ groups, selectedIds, onSelectedIdsChange, onRowClick, isFetching }: BoardTableProps) {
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

  const groupOfRow = useMemo(() => {
    const map = new Map<number, { key: string; label: string; count: number }>()
    for (const group of groups) {
      if (group.items.length === 0) continue
      map.set(group.items[0].id, { key: group.key, label: groupLabel(group.key, group.label), count: group.count })
    }
    return map
  }, [groups])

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
    <div className={cn("overflow-hidden rounded-[10px] border border-border bg-card", isFetching && "opacity-70")}>
      <table className="w-full border-collapse">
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
          {table.getRowModel().rows.map((row) => {
            const group = showGroupHeaders ? groupOfRow.get(row.original.id) : undefined
            const collapsed = group ? collapsedGroups.has(group.key) : false
            const rowGroupKey = groups.find((g) => g.items.some((i) => i.id === row.original.id))?.key
            const hiddenByCollapse = showGroupHeaders && rowGroupKey ? collapsedGroups.has(rowGroupKey) : false

            return (
              <Fragment key={row.id}>
                {group && (
                  <tr className="cursor-pointer bg-secondary/60 hover:bg-secondary" onClick={() => toggleGroup(group.key)}>
                    <td colSpan={boardColumns.length} className="border-b border-border px-3.5 py-2">
                      <span className="inline-flex items-center gap-1.5 text-xs font-bold text-foreground">
                        <ChevronDownIcon
                          className={cn("size-3.5 text-muted-foreground transition-transform", collapsed && "-rotate-90")}
                        />
                        {group.label}
                        <span className="font-mono text-[10.5px] font-medium text-muted-foreground">
                          {t("board.groupCount", { count: group.count })}
                        </span>
                      </span>
                    </td>
                  </tr>
                )}
                {!hiddenByCollapse && (
                  <tr
                    className="cursor-pointer border-b border-border last:border-b-0 hover:bg-secondary/50"
                    onClick={() => onRowClick(row.original.id)}
                  >
                    {row.getAllCells().map((cell) => (
                      <td key={cell.id} className="px-3 py-3 align-middle">
                        {flexRender(cell.column.columnDef.cell, cell.getContext())}
                      </td>
                    ))}
                  </tr>
                )}
              </Fragment>
            )
          })}
        </tbody>
      </table>
    </div>
  )
}
