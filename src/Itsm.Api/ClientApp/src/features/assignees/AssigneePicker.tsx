import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu"
import { Avatar, AvatarFallback } from "@/components/ui/avatar"
import { Tooltip, TooltipContent, TooltipTrigger } from "@/components/ui/tooltip"
import { MOCK_USERS } from "@/shared/api/mockUsers"
import { avatarColor, initials } from "@/shared/lib/format"
import { PlusIcon, StarIcon, XIcon } from "lucide-react"
import { t } from "@/shared/i18n"

export interface AssigneePickerItem {
  userId: number
  name: string
  isPrimary: boolean
}

/**
 * 담당자 칩 목록(대표 담당자 별 표시) + 추가 메뉴. 상태를 갖지 않는 표시용 컴포넌트로,
 * 상세 모달(서버 mutation)과 새 티켓 작성(로컬 state) 양쪽에서 재사용한다.
 */
export function AssigneePicker({
  assignees,
  onAdd,
  onRemove,
}: {
  assignees: AssigneePickerItem[]
  onAdd: (userId: number) => void
  onRemove: (userId: number) => void
}) {
  const candidates = MOCK_USERS.filter((u) => !assignees.some((a) => a.userId === u.id))

  return (
    <div className="flex flex-wrap items-center gap-2">
      {assignees.map((a) => (
        <div
          key={a.userId}
          className="flex items-center gap-1.5 rounded-full border border-border bg-secondary py-1 pr-2.5 pl-1 text-xs"
        >
          <Avatar size="sm" className="size-5">
            <AvatarFallback
              style={{ backgroundColor: avatarColor(a.name), color: "#0B1116" }}
              className="text-[9px] font-bold"
            >
              {initials(a.name)}
            </AvatarFallback>
          </Avatar>
          <span className="font-medium text-foreground">{a.name}</span>
          {a.isPrimary && (
            <Tooltip>
              <TooltipTrigger asChild>
                <StarIcon className="size-3 fill-priority-normal text-priority-normal" />
              </TooltipTrigger>
              <TooltipContent>{t("assignees.primary")}</TooltipContent>
            </Tooltip>
          )}
          <button
            type="button"
            className="text-muted-foreground hover:text-destructive"
            onClick={() => onRemove(a.userId)}
            aria-label={t("assignees.remove", { name: a.name })}
          >
            <XIcon className="size-3" />
          </button>
        </div>
      ))}

      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <button
            type="button"
            className="flex size-6 items-center justify-center rounded-full border border-dashed border-border text-muted-foreground hover:border-primary hover:text-primary"
            aria-label={t("assignees.add")}
          >
            <PlusIcon className="size-3.5" />
          </button>
        </DropdownMenuTrigger>
        <DropdownMenuContent>
          {candidates.length === 0 ? (
            <div className="px-2 py-1.5 text-xs text-muted-foreground">{t("assignees.noCandidates")}</div>
          ) : (
            candidates.map((u) => (
              <DropdownMenuItem key={u.id} onSelect={() => onAdd(u.id)}>
                {u.name} · {u.department}
              </DropdownMenuItem>
            ))
          )}
        </DropdownMenuContent>
      </DropdownMenu>
    </div>
  )
}
