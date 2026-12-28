import { UserAvatar } from "@/shared/components/UserAvatar"
import { Tooltip, TooltipContent, TooltipTrigger } from "@/components/ui/tooltip"
import { UserSearchPopover } from "@/features/users/UserSearchPopover"
import type { PickedUser } from "@/features/users/types"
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
  readOnly = false,
}: {
  assignees: AssigneePickerItem[]
  onAdd: (user: PickedUser) => void
  onRemove: (userId: number) => void
  /** 종료된 티켓 — 목록만 보여주고 추가·해제 버튼은 숨긴다. */
  readOnly?: boolean
}) {
  return (
    <div className="flex flex-wrap items-center gap-2">
      {assignees.map((a) => (
        <div
          key={a.userId}
          className="flex items-center gap-1.5 rounded-full border border-border bg-secondary py-1 pr-2.5 pl-1 text-xs"
        >
          <UserAvatar userId={a.userId} name={a.name} className="size-5" fallbackClassName="text-[9px]" />
          <span className="font-medium text-foreground">{a.name}</span>
          {a.isPrimary && (
            <Tooltip>
              <TooltipTrigger asChild>
                <StarIcon className="size-3 fill-priority-normal text-priority-normal" />
              </TooltipTrigger>
              <TooltipContent>{t("assignees.primary")}</TooltipContent>
            </Tooltip>
          )}
          {!readOnly && (
            <button
              type="button"
              className="text-muted-foreground hover:text-destructive"
              onClick={() => onRemove(a.userId)}
              aria-label={t("assignees.remove", { name: a.name })}
            >
              <XIcon className="size-3" />
            </button>
          )}
        </div>
      ))}

      {readOnly && assignees.length === 0 && <span className="text-xs text-muted-foreground">{t("assignees.unassigned")}</span>}
      {!readOnly && (
        <UserSearchPopover excludeUserIds={assignees.map((a) => a.userId)} onPick={onAdd}>
          <button
            type="button"
            className="flex size-6 items-center justify-center rounded-full border border-dashed border-border text-muted-foreground hover:border-primary hover:text-primary"
            aria-label={t("assignees.add")}
          >
            <PlusIcon className="size-3.5" />
          </button>
        </UserSearchPopover>
      )}
    </div>
  )
}
