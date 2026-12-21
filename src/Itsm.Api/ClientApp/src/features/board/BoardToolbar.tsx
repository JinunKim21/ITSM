import { useAppDispatch, useAppSelector } from "@/app/hooks"
import {
  DropdownMenu,
  DropdownMenuCheckboxItem,
  DropdownMenuContent,
  DropdownMenuLabel,
  DropdownMenuRadioGroup,
  DropdownMenuRadioItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { PRIORITY_META, STATUS_META } from "@/shared/lib/enumMeta"
import { useClassificationsQuery } from "@/features/classification/api"
import type { ClassificationItemDto } from "@/features/classification/types"
import { GROUP_BY_LABELS, SORT_BY_LABELS } from "./labels"
import {
  setCategoryFilter,
  setGroupBy,
  setPriorityFilter,
  setSearch,
  setSort,
  setStatusFilter,
  setSystemFilter,
} from "./boardSlice"
import type { TicketPriority, TicketStatus } from "@/shared/api/types"
import type { GroupByOption, SortByOption } from "./types"
import { ChevronDownIcon } from "lucide-react"
import { cn } from "@/lib/utils"
import { useState } from "react"
import { t } from "@/shared/i18n"

const PRIORITY_OPTIONS: TicketPriority[] = ["Urgent", "Normal"]
const STATUS_OPTIONS: TicketStatus[] = ["Received", "Triage", "InProgress", "Resolved", "Reopened", "Closed"]
const GROUP_BY_OPTIONS: GroupByOption[] = ["status", "assignee", "priority", "system", "category", "none"]
const SORT_BY_OPTIONS: SortByOption[] = ["updatedAt", "createdAt", "priority", "status", "ticketNumber"]

/**
 * 필터 항목. 체크 표시(오른쪽 아이콘)는 좁은 메뉴에서 글자와 겹쳐서 숨기고,
 * 선택된 항목은 배경·글자색으로 표시한다(Radix가 data-state="checked"를 붙임).
 */
const FILTER_ITEM =
  "pr-2 [&>[data-slot=dropdown-menu-checkbox-item-indicator]]:hidden " +
  "data-[state=checked]:bg-primary/10 data-[state=checked]:font-semibold data-[state=checked]:text-primary " +
  "data-[state=checked]:focus:bg-primary/15 data-[state=checked]:focus:text-primary"

/**
 * 시스템·카테고리 필터 체크 항목. 사용 안 함 항목도 넣는다(그 항목의 기존 티켓을 찾을 수 있게) — 흐리게 표시.
 */
function IdCheckboxItems({
  items,
  selected,
  onChange,
}: {
  items: ClassificationItemDto[] | undefined
  selected: number[]
  onChange: (ids: number[]) => void
}) {
  return (
    <>
      {items?.map((item) => (
        <DropdownMenuCheckboxItem
          key={item.id}
          checked={selected.includes(item.id)}
          onCheckedChange={(checked) =>
            onChange(checked ? [...selected, item.id] : selected.filter((x) => x !== item.id))
          }
          onSelect={(e) => e.preventDefault()}
          className={cn(FILTER_ITEM, !item.isActive && !selected.includes(item.id) && "text-muted-foreground")}
        >
          {item.name}
        </DropdownMenuCheckboxItem>
      ))}
    </>
  )
}

export function BoardToolbar() {
  const dispatch = useAppDispatch()
  const { status, priority, systemIds, categoryIds, groupBy, sortBy, sortDir, search } = useAppSelector((s) => s.board)
  const classifications = useClassificationsQuery().data
  const [searchDraft, setSearchDraft] = useState(search)

  const filterCount = status.length + priority.length + systemIds.length + categoryIds.length
  const trigger = "flex items-center gap-1.5 rounded-lg border border-border bg-secondary px-3 py-2 text-[12.5px] font-semibold text-muted-foreground hover:text-foreground hover:border-muted-foreground transition-colors"
  const triggerActive = "border-primary text-primary bg-primary/10 hover:border-primary"

  return (
    <div className="mb-3.5 flex flex-wrap items-center gap-2">
      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <button type="button" className={cn(trigger, filterCount > 0 && triggerActive)}>
            <ChevronDownIcon className="size-3.5" />
            {t("board.toolbar.filter")}
            {filterCount > 0 && ` (${filterCount})`}
          </button>
        </DropdownMenuTrigger>
        <DropdownMenuContent>
          <DropdownMenuLabel>{t("board.toolbar.status")}</DropdownMenuLabel>
          {STATUS_OPTIONS.map((opt) => (
            <DropdownMenuCheckboxItem
              key={opt}
              checked={status.includes(opt)}
              onCheckedChange={(checked) =>
                dispatch(setStatusFilter(checked ? [...status, opt] : status.filter((s) => s !== opt)))
              }
              onSelect={(e) => e.preventDefault()}
              className={FILTER_ITEM}
            >
              {STATUS_META[opt].label}
            </DropdownMenuCheckboxItem>
          ))}
          <DropdownMenuSeparator />
          <DropdownMenuLabel>{t("board.toolbar.system")}</DropdownMenuLabel>
          <IdCheckboxItems
            items={classifications?.systems}
            selected={systemIds}
            onChange={(ids) => dispatch(setSystemFilter(ids))}
          />
          <DropdownMenuSeparator />
          <DropdownMenuLabel>{t("board.toolbar.category")}</DropdownMenuLabel>
          <IdCheckboxItems
            items={classifications?.categories}
            selected={categoryIds}
            onChange={(ids) => dispatch(setCategoryFilter(ids))}
          />
          <DropdownMenuSeparator />
          <DropdownMenuLabel>{t("board.toolbar.priority")}</DropdownMenuLabel>
          {PRIORITY_OPTIONS.map((opt) => (
            <DropdownMenuCheckboxItem
              key={opt}
              checked={priority.includes(opt)}
              onCheckedChange={(checked) =>
                dispatch(setPriorityFilter(checked ? [...priority, opt] : priority.filter((p) => p !== opt)))
              }
              onSelect={(e) => e.preventDefault()}
              className={FILTER_ITEM}
            >
              {PRIORITY_META[opt].label}
            </DropdownMenuCheckboxItem>
          ))}
        </DropdownMenuContent>
      </DropdownMenu>

      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <button type="button" className={cn(trigger, triggerActive)}>
            <ChevronDownIcon className="size-3.5" />
            {t("board.toolbar.groupBy", { value: GROUP_BY_LABELS[groupBy] })}
          </button>
        </DropdownMenuTrigger>
        <DropdownMenuContent>
          <DropdownMenuRadioGroup value={groupBy} onValueChange={(v) => dispatch(setGroupBy(v as GroupByOption))}>
            {GROUP_BY_OPTIONS.map((opt) => (
              <DropdownMenuRadioItem key={opt} value={opt}>
                {GROUP_BY_LABELS[opt]}
              </DropdownMenuRadioItem>
            ))}
          </DropdownMenuRadioGroup>
        </DropdownMenuContent>
      </DropdownMenu>

      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <button type="button" className={trigger}>
            <ChevronDownIcon className="size-3.5" />
            {t("board.toolbar.sort", { value: SORT_BY_LABELS[sortBy] })}
          </button>
        </DropdownMenuTrigger>
        <DropdownMenuContent>
          <DropdownMenuRadioGroup
            value={sortBy}
            onValueChange={(v) => dispatch(setSort({ sortBy: v as SortByOption }))}
          >
            {SORT_BY_OPTIONS.map((opt) => (
              <DropdownMenuRadioItem key={opt} value={opt}>
                {SORT_BY_LABELS[opt]}
              </DropdownMenuRadioItem>
            ))}
          </DropdownMenuRadioGroup>
          <DropdownMenuSeparator />
          <DropdownMenuRadioGroup
            value={sortDir}
            onValueChange={(v) => dispatch(setSort({ sortBy, sortDir: v as "asc" | "desc" }))}
          >
            <DropdownMenuRadioItem value="desc">{t("board.toolbar.desc")}</DropdownMenuRadioItem>
            <DropdownMenuRadioItem value="asc">{t("board.toolbar.asc")}</DropdownMenuRadioItem>
          </DropdownMenuRadioGroup>
        </DropdownMenuContent>
      </DropdownMenu>

      <div className="flex-1" />

      <form
        onSubmit={(e) => {
          e.preventDefault()
          dispatch(setSearch(searchDraft))
        }}
      >
        <Input
          value={searchDraft}
          onChange={(e) => setSearchDraft(e.target.value)}
          placeholder={t("board.toolbar.searchPlaceholder")}
          className="h-9 w-[220px] bg-secondary text-[12.5px]"
        />
      </form>
      {search && (
        <Button
          type="button"
          variant="ghost"
          size="sm"
          onClick={() => {
            setSearchDraft("")
            dispatch(setSearch(""))
          }}
        >
          {t("board.toolbar.clearSearch")}
        </Button>
      )}
    </div>
  )
}
