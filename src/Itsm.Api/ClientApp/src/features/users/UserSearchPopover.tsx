import { useState, type KeyboardEvent, type ReactNode } from "react"
import { useQueryClient } from "@tanstack/react-query"
import { toast } from "sonner"
import { LoaderCircleIcon, SearchIcon } from "lucide-react"
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover"
import { cn } from "@/lib/utils"
import { ApiError } from "@/shared/api/client"
import { UserAvatar } from "@/shared/components/UserAvatar"
import { avatarColor, initials } from "@/shared/lib/format"
import { t } from "@/shared/i18n"
import { useDebounced } from "@/shared/lib/useDebounced"
import { toPickedUser, USER_SEARCH_DEBOUNCE_MS, useUserSearchQuery } from "./api"
import type { PickedUser, UserSearchItemDto } from "./types"


/**
 * 이름으로 사람을 찾아 고르는 팝오버 — 요청자·담당자·참조자·일괄 담당자 지정이 함께 쓴다.
 * 서버(GET /api/users/search)가 회사 디렉터리(Microsoft Graph)에서 찾는다. 아직 ITSM에 없는 사람을 고르면
 * POST /api/users/directory/{oid}로 ITSM 사용자를 만든 뒤 그 id로 onPick을 부른다.
 * children이 트리거(버튼)다. suggestions를 주면 검색어를 치기 전에 그 사람들을 먼저 보여 준다(예: 요청자 = 나) —
 * 열자마자 Enter로 첫 추천을 고를 수 있다.
 */
export function UserSearchPopover({
  children,
  excludeUserIds = [],
  onPick,
  suggestions = [],
  align = "start",
}: {
  children: ReactNode
  /** 이미 고른 사람 — 목록에 "이미 추가됨"으로 보이고 고를 수 없다. */
  excludeUserIds?: number[]
  onPick: (user: PickedUser) => void
  /** 검색 전에 먼저 보여 줄 사람. note는 이름 옆 작은 표시(예: "나"). */
  suggestions?: (PickedUser & { note?: string })[]
  align?: "start" | "center" | "end"
}) {
  const [open, setOpen] = useState(false)
  const [query, setQuery] = useState("")
  const [active, setActive] = useState(0)
  const [picking, setPicking] = useState<string | null>(null)
  const queryClient = useQueryClient()

  const term = useDebounced(query.trim(), USER_SEARCH_DEBOUNCE_MS)
  const search = useUserSearchQuery(term)
  const suggested: UserSearchItemDto[] = suggestions.map((u) => ({
    userId: u.id,
    entraObjectId: null,
    name: u.name,
    email: "",
    department: u.department,
    jobTitle: null,
  }))
  const results = term ? (search.data ?? []) : suggested
  const noteFor = (r: UserSearchItemDto) => (term ? undefined : suggestions.find((u) => u.id === r.userId)?.note)
  const isExcluded = (r: UserSearchItemDto) => r.userId !== null && excludeUserIds.includes(r.userId)

  const changeOpen = (next: boolean) => {
    setOpen(next)
    if (!next) {
      setQuery("")
      setActive(0)
    }
  }

  const pick = async (r: UserSearchItemDto) => {
    if (isExcluded(r) || picking) return
    const key = r.entraObjectId ?? String(r.userId)
    try {
      if (r.userId === null) setPicking(key)
      onPick(await toPickedUser(r, queryClient))
      changeOpen(false)
    } catch (err) {
      toast.error(err instanceof ApiError ? err.message : t("users.addFailed"))
    } finally {
      setPicking(null)
    }
  }

  const onKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (results.length === 0) return
    if (e.key === "ArrowDown") {
      e.preventDefault()
      setActive((i) => (i + 1) % results.length)
    } else if (e.key === "ArrowUp") {
      e.preventDefault()
      setActive((i) => (i - 1 + results.length) % results.length)
    } else if (e.key === "Enter") {
      e.preventDefault()
      const r = results[Math.min(active, results.length - 1)]
      if (r) void pick(r)
    }
  }

  let status: string | null = null
  if (!term) status = t("users.typeToSearch")
  else if (search.isError) status = t("users.searchFailed")
  else if (search.isPending) status = t("users.searching")
  else if (results.length === 0) status = t("users.noResults")

  return (
    <Popover open={open} onOpenChange={changeOpen}>
      <PopoverTrigger asChild>{children}</PopoverTrigger>
      <PopoverContent align={align} className="w-80 p-0">
        <div className="flex items-center gap-2 border-b border-border px-3">
          <SearchIcon className="size-3.5 shrink-0 text-muted-foreground" />
          <input
            autoFocus
            value={query}
            onChange={(e) => {
              setQuery(e.target.value)
              setActive(0)
            }}
            onKeyDown={onKeyDown}
            placeholder={t("users.searchPlaceholder")}
            aria-label={t("users.searchPlaceholder")}
            className="h-9 w-full bg-transparent text-sm outline-none placeholder:text-muted-foreground"
          />
          {search.isFetching && term && <LoaderCircleIcon className="size-3.5 shrink-0 animate-spin text-muted-foreground" />}
        </div>

        <div className="max-h-72 overflow-y-auto p-1" role="listbox">
          {status && results.length === 0 ? (
            <div className="px-2 py-3 text-center text-xs text-muted-foreground">{status}</div>
          ) : (
            results.map((r, i) => {
              const note = noteFor(r)
              const excluded = isExcluded(r)
              const key = r.entraObjectId ?? String(r.userId)
              const subtitle = [r.department, r.jobTitle].filter(Boolean).join(" · ") || r.email
              return (
                <button
                  key={key}
                  type="button"
                  role="option"
                  aria-selected={i === active}
                  disabled={excluded || picking !== null}
                  onMouseEnter={() => setActive(i)}
                  onClick={() => void pick(r)}
                  className={cn(
                    "flex w-full items-center gap-2.5 rounded-md px-2 py-1.5 text-left text-xs",
                    i === active && !excluded && "bg-accent text-accent-foreground",
                    excluded && "opacity-50",
                  )}
                >
                  {r.userId !== null ? (
                    <UserAvatar userId={r.userId} name={r.name} className="size-7 shrink-0" fallbackClassName="text-[10px]" />
                  ) : (
                    <span
                      className="flex size-7 shrink-0 items-center justify-center rounded-full text-[10px] font-bold"
                      style={{ backgroundColor: avatarColor(r.name), color: "#0B1116" }}
                    >
                      {initials(r.name)}
                    </span>
                  )}
                  <span className="min-w-0 flex-1">
                    <span className="block truncate font-medium text-foreground">
                      {r.name}
                      {note && <span className="ml-1.5 rounded bg-primary/15 px-1 py-px text-[10px] font-bold text-primary">{note}</span>}
                    </span>
                    <span className="block truncate text-muted-foreground">{subtitle}</span>
                  </span>
                  {excluded && <span className="shrink-0 text-[11px] text-muted-foreground">{t("users.alreadyAdded")}</span>}
                  {picking === key && <LoaderCircleIcon className="size-3.5 shrink-0 animate-spin text-muted-foreground" />}
                </button>
              )
            })
          )}
          {!term && results.length > 0 && (
            <div className="px-2 pt-1.5 pb-1 text-[11px] text-muted-foreground">{t("users.typeToSearchOthers")}</div>
          )}
        </div>
      </PopoverContent>
    </Popover>
  )
}
