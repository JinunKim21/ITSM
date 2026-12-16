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
import { PRIORITY_META, STATUS_META, TYPE_META } from "@/shared/lib/enumMeta"
import { GROUP_BY_LABELS, SORT_BY_LABELS } from "./labels"
import { setGroupBy, setPriorityFilter, setSearch, setSort, setStatusFilter, setTypeFilter } from "./boardSlice"
import type { TicketPriority, TicketStatus, TicketType } from "@/shared/api/types"
import type { GroupByOption, SortByOption } from "./types"
import { ChevronDownIcon } from "lucide-react"
import { cn } from "@/lib/utils"
import { useState } from "react"
import { t } from "@/shared/i18n"

const TYPE_OPTIONS: TicketType[] = ["Hardware", "Account", "Software", "Network"]
const PRIORITY_OPTIONS: TicketPriority[] = ["Urgent", "Normal"]
const STATUS_OPTIONS: TicketStatus[] = ["Received", "Triage", "InProgress", "Resolved", "Reopened", "Closed"]
const GROUP_BY_OPTIONS: GroupByOption[] = ["status", "assignee", "priority", "type", "none"]
const SORT_BY_OPTIONS: SortByOption[] = ["updatedAt", "createdAt", "priority", "status", "ticketNumber"]

export function BoardToolbar() {
  const dispatch = useAppDispatch()
  const { status, priority, type, groupBy, sortBy, sortDir, search } = useAppSelector((s) => s.board)
  const [searchDraft, setSearchDraft] = useState(search)

  const filterCount = status.length + priority.length + type.length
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
            >
              {STATUS_META[opt].label}
            </DropdownMenuCheckboxItem>
          ))}
          <DropdownMenuSeparator />
          <DropdownMenuLabel>{t("board.toolbar.type")}</DropdownMenuLabel>
          {TYPE_OPTIONS.map((opt) => (
            <DropdownMenuCheckboxItem
              key={opt}
              checked={type.includes(opt)}
              onCheckedChange={(checked) =>
                dispatch(setTypeFilter(checked ? [...type, opt] : type.filter((x) => x !== opt)))
              }
              onSelect={(e) => e.preventDefault()}
            >
              {TYPE_META[opt]}
            </DropdownMenuCheckboxItem>
          ))}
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
