import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSub,
  DropdownMenuSubContent,
  DropdownMenuSubTrigger,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu"
import { Avatar, AvatarFallback } from "@/components/ui/avatar"
import { Tooltip, TooltipContent, TooltipTrigger } from "@/components/ui/tooltip"
import { MOCK_USERS } from "@/api/mockUsers"
import { avatarColor, initials } from "@/lib/format"
import { cn } from "@/lib/utils"
import type { ObserverRole } from "@/api/types"
import { PlusIcon, XIcon } from "lucide-react"

export const OBSERVER_ROLE_META: Record<ObserverRole, { label: string; addLabel: string; className: string }> = {
  Cc: { label: "CC", addLabel: "CC로 추가", className: "border-border text-muted-foreground" },
  Supervisor: { label: "감독", addLabel: "감독자로 추가", className: "border-primary/40 text-primary" },
}

const ROLES: ObserverRole[] = ["Cc", "Supervisor"]

export interface ObserverPickerItem {
  userId: number
  name: string
  role: ObserverRole
}

/**
 * 참조자(CC/감독) 칩 목록 + 추가 메뉴. 상태를 갖지 않는 표시용 컴포넌트로,
 * 상세 드로어(서버 mutation)와 새 티켓 폼(로컬 state) 양쪽에서 재사용한다.
 * 역할 배지를 누르면 CC ↔ 감독 전환.
 */
export function ObserverPicker({
  observers,
  excludeUserIds = [],
  onAdd,
  onRemove,
  onChangeRole,
}: {
  observers: ObserverPickerItem[]
  /** 후보에서 뺄 사용자(예: 담당자). 이미 참조자인 사람은 자동으로 빠진다. */
  excludeUserIds?: number[]
  onAdd: (userId: number, role: ObserverRole) => void
  onRemove: (userId: number) => void
  onChangeRole: (userId: number, role: ObserverRole) => void
}) {
  const candidates = MOCK_USERS.filter(
    (u) => !excludeUserIds.includes(u.id) && !observers.some((o) => o.userId === u.id),
  )

  return (
    <div className="flex flex-wrap items-center gap-2">
      {observers.map((o) => {
        const meta = OBSERVER_ROLE_META[o.role]
        const nextRole: ObserverRole = o.role === "Cc" ? "Supervisor" : "Cc"
        return (
          <div
            key={o.userId}
            className="flex items-center gap-1.5 rounded-full border border-border bg-secondary py-1 pr-2.5 pl-1 text-xs"
          >
            <Avatar size="sm" className="size-5">
              <AvatarFallback
                style={{ backgroundColor: avatarColor(o.name), color: "#0B1116" }}
                className="text-[9px] font-bold"
              >
                {initials(o.name)}
              </AvatarFallback>
            </Avatar>
            <span className="font-medium text-foreground">{o.name}</span>
            <Tooltip>
              <TooltipTrigger asChild>
                <button
                  type="button"
                  className={cn("rounded border px-1 text-[10px] leading-4 font-semibold", meta.className)}
                  onClick={() => onChangeRole(o.userId, nextRole)}
                >
                  {meta.label}
                </button>
              </TooltipTrigger>
              <TooltipContent>{OBSERVER_ROLE_META[nextRole].label}(으)로 전환</TooltipContent>
            </Tooltip>
            <button
              type="button"
              className="text-muted-foreground hover:text-destructive"
              onClick={() => onRemove(o.userId)}
              aria-label={`${o.name} 참조 해제`}
            >
              <XIcon className="size-3" />
            </button>
          </div>
        )
      })}

      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <button
            type="button"
            className="flex size-6 items-center justify-center rounded-full border border-dashed border-border text-muted-foreground hover:border-primary hover:text-primary"
            aria-label="참조자 추가"
          >
            <PlusIcon className="size-3.5" />
          </button>
        </DropdownMenuTrigger>
        <DropdownMenuContent>
          {candidates.length === 0 ? (
            <div className="px-2 py-1.5 text-xs text-muted-foreground">추가할 후보가 없어요</div>
          ) : (
            ROLES.map((role) => (
              <DropdownMenuSub key={role}>
                <DropdownMenuSubTrigger>{OBSERVER_ROLE_META[role].addLabel}</DropdownMenuSubTrigger>
                <DropdownMenuSubContent>
                  {candidates.map((u) => (
                    <DropdownMenuItem key={u.id} onSelect={() => onAdd(u.id, role)}>
                      {u.name} · {u.department}
                    </DropdownMenuItem>
                  ))}
                </DropdownMenuSubContent>
              </DropdownMenuSub>
            ))
          )}
        </DropdownMenuContent>
      </DropdownMenu>
    </div>
  )
}
